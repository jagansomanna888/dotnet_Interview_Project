using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Orders;

/// <summary>Offset-paged order search for staff; customers can only ever search their own orders.</summary>
internal sealed class SearchOrdersQueryHandler(IOrderQueries queries, ICurrentUser currentUser)
    : IQueryHandler<SearchOrdersQuery, PagedResult<OrderSummaryDto>>
{
    public async Task<Result<PagedResult<OrderSummaryDto>>> HandleAsync(SearchOrdersQuery query, CancellationToken cancellationToken)
    {
        var criteria = query.Criteria;

        if (!currentUser.IsStaff())
        {
            if (currentUser.UserId is not { } userId)
                return Error.Unauthorized("Auth.NotAuthenticated", "You must be logged in.");

            // FORCE the filter, ignoring whatever the client sent. Trusting a client-supplied CustomerId
            // would let any customer read everybody's orders (Handbook §13.5).
            // "with" copies the record and changes one property (Handbook §9.3).
            criteria = criteria with { CustomerId = userId };
        }

        // Math.Clamp keeps the value inside a range. PageSize 1_000_000 would load the whole table (Handbook §12.10, §20.1).
        criteria = criteria with
        {
            Page = Math.Max(1, criteria.Page),
            PageSize = Math.Clamp(criteria.PageSize, 1, 100)
        };

        var page = await queries.SearchAsync(criteria, cancellationToken);
        return page;
    }
}
