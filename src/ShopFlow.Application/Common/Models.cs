namespace ShopFlow.Application.Common;

/// <summary>
/// One page of results for OFFSET pagination (<c>Skip/Take</c>, Handbook §12.10).
/// Generic record: works for any item type (Handbook §4.3).
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

/// <summary>
/// One page for KEYSET (cursor) pagination – stays fast on deep pages because SQL uses
/// <c>WHERE (CreatedAt, Id) &lt; (@lastCreatedAt, @lastId)</c> instead of skipping rows (Handbook §12.10).
/// </summary>
/// <param name="NextCursor">Opaque token for the next page; null when there are no more items.</param>
public sealed record KeysetPage<T>(IReadOnlyList<T> Items, string? NextCursor);

/// <summary>Central list of cache keys so the same string is never typed twice.</summary>
public static class CacheKeys
{
    public static string Product(Guid id) => $"product:{id}";
    public static string ExchangeRate(string from, string to) => $"fx:{from}:{to}";
}
