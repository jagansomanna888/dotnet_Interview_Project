using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Users;

namespace ShopFlow.Application.Features.Orders;

/// <summary>
/// Charges the customer through the chosen payment provider and marks the order as paid.
/// Safe to call twice (idempotent, Handbook §12.1, §20.4).
/// </summary>
internal sealed class PayOrderCommandHandler(
    IOrderRepository orders,
    ICurrentUser currentUser,
    IPaymentGatewayFactory gatewayFactory,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<PayOrderCommand, PaymentReceiptDto>
{
    public async Task<Result<PaymentReceiptDto>> HandleAsync(PayOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(command.OrderId, cancellationToken);
        if (order is null)
            return Error.NotFound("Order.NotFound", $"Order '{command.OrderId}' was not found.");

        // Resource-based authorization (Handbook §13.3): customers pay only THEIR orders; an Admin may pay any.
        if (!currentUser.IsInRole(Roles.Admin) && !currentUser.Owns(order.CustomerId))
            return Error.Forbidden("Order.NotOwner", "You can only pay your own orders.");

        // IDEMPOTENCY (1): already paid → return the same receipt instead of an error or a second charge.
        // A mobile app that retries after a timeout then gets a normal success (Handbook §12.1).
        if (order.Status == OrderStatus.Paid && order.PaymentReference is not null)
            return new PaymentReceiptDto(order.Id, order.PaymentReference, order.Total.Amount, order.Currency, command.Provider);

        // Check BEFORE taking money. Charging first and then discovering the order is cancelled = refund problem.
        if (!order.IsPlaced || order.Status != OrderStatus.Pending)
            return Error.BusinessRule("Order.NotPayable", $"An order with status {order.Status} cannot be paid.");

        // Factory + Strategy (Handbook §3.3, §3.4): the factory picks the implementation by name.
        var gateway = gatewayFactory.Get(command.Provider);
        if (gateway is null)
            return Error.Validation("Payment.UnknownProvider",
                $"Unknown payment provider '{command.Provider}'. Supported: {string.Join(", ", gatewayFactory.SupportedProviders)}.");

        // IDEMPOTENCY (2): the same key for the same order. If the charge works but our SaveChanges fails
        // (Handbook §20.4), the retry sends the SAME key and the provider returns the first result instead of charging twice.
        var paymentRequest = new PaymentRequest(
            order.Id, order.OrderNumber, order.Total.Amount, order.Currency, IdempotencyKey: $"order-{order.Id}");

        var payment = await gateway.ChargeAsync(paymentRequest, cancellationToken);

        // A declined card is an expected business outcome → Result, not exception (Handbook §8.5).
        if (!payment.Succeeded || payment.Reference is null)
            return Error.BusinessRule("Payment.Failed", payment.FailureReason ?? "The payment was declined.");

        order.MarkAsPaid(payment.Reference, timeProvider.GetUtcNow());   // raises OrderPaidDomainEvent
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new PaymentReceiptDto(order.Id, payment.Reference, order.Total.Amount, order.Currency, gateway.Name);
    }
}
