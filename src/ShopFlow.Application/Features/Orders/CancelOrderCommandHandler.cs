using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Orders;

/// <summary>Cancels an order. Allowed for the order's owner, and for managers and admins.</summary>
internal sealed class CancelOrderCommandHandler(
    IOrderRepository orders,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CancelOrderCommand>
{
    public async Task<Result> HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(command.OrderId, cancellationToken);
        if (order is null)
            return Error.NotFound("Order.NotFound", $"Order '{command.OrderId}' was not found.");

        // Owner OR staff (Handbook §13.3). 403 Forbidden = "I know who you are, but you may not do this" (Handbook §13.1).
        if (!currentUser.IsStaff() && !currentUser.Owns(order.CustomerId))
            return Error.Forbidden("Order.NotOwner", "You can only cancel your own orders.");

        // The entity decides whether the current status allows cancelling (it throws BusinessRuleException otherwise).
        order.Cancel(command.Reason.Trim(), timeProvider.GetUtcNow());   // raises OrderCancelledDomainEvent

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
