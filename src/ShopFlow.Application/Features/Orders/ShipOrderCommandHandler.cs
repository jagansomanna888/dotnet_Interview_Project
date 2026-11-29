using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Orders;

/// <summary>
/// Marks a paid order as shipped. The role/region rule ("a manager ships only orders of their region") is checked in the API
/// with the SameRegion policy (resource-based authorization, Handbook §13.3). The state rule ("only paid orders")
/// lives in <c>Order.Ship</c>, which throws a BusinessRuleException (HTTP 422) otherwise.
/// </summary>
internal sealed class ShipOrderCommandHandler(
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<ShipOrderCommand>
{
    public async Task<Result> HandleAsync(ShipOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(command.OrderId, cancellationToken);
        if (order is null)
            return Error.NotFound("Order.NotFound", $"Order '{command.OrderId}' was not found.");

        order.Ship(timeProvider.GetUtcNow());

        // Two managers clicking "ship" at once: the order's RowVersion makes the second save fail with 409 (Handbook §14.7).
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
