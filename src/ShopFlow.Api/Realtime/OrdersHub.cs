using ShopFlow.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ShopFlow.Api.Authorization;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Api.Realtime;

/// <summary>
/// SignalR hub: browsers connect here (<c>/hubs/orders</c>) and receive live "OrderStatusChanged" messages.
/// The server pushes messages through <see cref="SignalROrderNotifier"/>; clients call no hub methods.
/// </summary>
/// <remarks>
/// Groups decide who hears what: <c>user:{id}</c> = one customer's own orders, <c>staff</c> = managers and admins.
/// </remarks>
[Authorize]
public sealed class OrdersHub : Hub
{
    public const string StaffGroup = "staff";

    public static string UserGroup(Guid userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        // Context.User comes from the JWT (sent as ?access_token= for WebSockets, see AddApiServices).
        if (Guid.TryParse(Context.User?.FindFirst(ShopFlowClaims.UserId)?.Value, out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        }

        var role = Context.User?.FindFirst(ShopFlowClaims.Role)?.Value;
        if (role is Roles.Manager or Roles.Admin) // 'is' with 'or' pattern (Handbook §9.2)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
        }

        await base.OnConnectedAsync();
    }
}
