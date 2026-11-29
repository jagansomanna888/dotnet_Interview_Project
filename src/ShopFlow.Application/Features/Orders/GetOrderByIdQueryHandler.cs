using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Orders;

/// <summary>Reads one order with its items through the fast query side (CQRS, Handbook §18.3).</summary>
internal sealed class GetOrderByIdQueryHandler(IOrderQueries queries, ICurrentUser currentUser)
    : IQueryHandler<GetOrderByIdQuery, OrderDetailsDto>
{
    public async Task<Result<OrderDetailsDto>> HandleAsync(GetOrderByIdQuery query, CancellationToken cancellationToken)
    {
        var order = await queries.GetByIdAsync(query.OrderId, cancellationToken);

        // Design choice: a customer asking for SOMEONE ELSE'S order gets 404, not 403.
        // A 403 would confirm "this order id exists", which helps an attacker who guesses ids (Handbook §13.5).
        // For read endpoints the safest answer is "nothing here for you". (Cancel/Pay use 403 because the caller
        // already knew the order and the action itself is what is refused.)
        if (order is null || (!currentUser.IsStaff() && !currentUser.Owns(order.CustomerId)))
            return Error.NotFound("Order.NotFound", $"Order '{query.OrderId}' was not found.");

        return order;
    }
}
