using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Orders;

/// <summary>
/// "Infinite scroll" feed of the caller's orders using KEYSET pagination (Handbook §12.10).
/// </summary>
/// <remarks>
/// Offset paging (<c>OFFSET 100000 ROWS</c>) makes SQL read and throw away 100000 rows; keyset paging jumps straight
/// to "rows older than the last one you saw" using the index, so page 1 and page 1000 cost the same (Handbook §15.6).
/// </remarks>
internal sealed class GetMyOrdersFeedQueryHandler(IOrderQueries queries, ICurrentUser currentUser)
    : IQueryHandler<GetMyOrdersFeedQuery, KeysetPage<OrderSummaryDto>>
{
    public async Task<Result<KeysetPage<OrderSummaryDto>>> HandleAsync(GetMyOrdersFeedQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } customerId)
            return Error.Unauthorized("Auth.NotAuthenticated", "You must be logged in.");

        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        DateTimeOffset? beforeCreatedAt = null;
        Guid? beforeId = null;

        // No cursor = first page.
        if (!string.IsNullOrWhiteSpace(query.Cursor))
        {
            if (!OrderFeedCursor.TryDecode(query.Cursor, out var createdAt, out var id))
                return Error.Validation("Cursor.Invalid", "The cursor is not valid.");

            beforeCreatedAt = createdAt;
            beforeId = id;
        }

        // Ask for ONE EXTRA row. If we get pageSize + 1 rows, there is a next page, without a separate COUNT(*) query.
        var rows = await queries.GetFeedAsync(customerId, beforeCreatedAt, beforeId, pageSize + 1, cancellationToken);

        var hasMore = rows.Count > pageSize;
        var items = hasMore ? rows.Take(pageSize).ToList() : rows;   // drop the extra row

        // The cursor points at the LAST item we actually return (not the extra one).
        var nextCursor = hasMore ? OrderFeedCursor.Encode(items[^1].CreatedAtUtc, items[^1].Id) : null;

        return new KeysetPage<OrderSummaryDto>(items, nextCursor);
    }
}
