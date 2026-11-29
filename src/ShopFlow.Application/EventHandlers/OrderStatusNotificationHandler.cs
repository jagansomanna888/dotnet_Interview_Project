using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Application.EventHandlers;

/// <summary>
/// Pushes a live "status changed" message to the customer's browser (SignalR, behind <see cref="IOrderNotifier"/>)
/// when an order is paid, shipped or cancelled.
/// </summary>
/// <remarks>
/// <b>One class, three interfaces.</b> A class may implement the same generic interface several times with different
/// type arguments (Handbook §4.3). The three events need identical work (look up the customer, notify), so one class avoids
/// three near-copies. The DI scan in <c>AddApplication</c> registers each closed interface separately, so the dispatcher
/// still finds this class for each of the three event types.
/// </remarks>
internal sealed class OrderStatusNotificationHandler(
    IOrderQueries orderQueries,
    IOrderNotifier notifier,
    ILogger<OrderStatusNotificationHandler> logger)
    : IDomainEventHandler<OrderPaidDomainEvent>,
      IDomainEventHandler<OrderShippedDomainEvent>,
      IDomainEventHandler<OrderCancelledDomainEvent>
{
    public Task HandleAsync(OrderPaidDomainEvent domainEvent, CancellationToken cancellationToken) =>
        NotifyAsync(domainEvent.OrderId, nameof(OrderStatus.Paid), cancellationToken);

    public Task HandleAsync(OrderShippedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        NotifyAsync(domainEvent.OrderId, nameof(OrderStatus.Shipped), cancellationToken);

    public Task HandleAsync(OrderCancelledDomainEvent domainEvent, CancellationToken cancellationToken) =>
        NotifyAsync(domainEvent.OrderId, nameof(OrderStatus.Cancelled), cancellationToken);

    private async Task NotifyAsync(Guid orderId, string status, CancellationToken cancellationToken)
    {
        // The events only carry the order id, but SignalR needs the customer id to find the right browser group.
        // The read-side query is enough here: no tracking, no entity needed (CQRS, Handbook §18.3).
        var order = await orderQueries.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
        {
            logger.LogWarning("Order {OrderId} not found; cannot send {Status} notification", orderId, status);
            return;
        }

        await notifier.OrderStatusChangedAsync(order.Id, order.CustomerId, order.OrderNumber, status, cancellationToken);
    }
}
