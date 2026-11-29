using Microsoft.AspNetCore.SignalR;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Api.Realtime;

/// <summary>
/// Implements the Application port <see cref="IOrderNotifier"/> with SignalR. Application code calls the interface
/// and never learns that SignalR exists (Dependency Inversion, Handbook §3.1; Observer pattern, §3.7).
/// </summary>
/// <remarks>
/// <see cref="IHubContext{THub}"/> lets code OUTSIDE a hub (here: a domain event handler) send messages to clients.
/// It is a singleton, so this class can be registered as a singleton too (no captive dependency, Handbook §11.3).
/// </remarks>
public sealed class SignalROrderNotifier(IHubContext<OrdersHub> hubContext) : IOrderNotifier
{
    public const string EventName = "OrderStatusChanged";

    public async Task OrderStatusChangedAsync(Guid orderId, Guid customerId, string orderNumber, string status,
        CancellationToken cancellationToken = default)
    {
        var payload = new { orderId, orderNumber, status };

        // The owner sees their own order change, and all staff see every change.
        await hubContext.Clients.Group(OrdersHub.UserGroup(customerId))
            .SendAsync(EventName, payload, cancellationToken);
        await hubContext.Clients.Group(OrdersHub.StaffGroup)
            .SendAsync(EventName, payload, cancellationToken);
    }
}
