using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Filtered, sorted, paged product list. Not cached: the number of filter combinations is huge, so the hit rate would be low
/// (Handbook §16.1 "what should you cache?"). The query side skips the domain model and projects straight to DTOs (CQRS, Handbook §18.3).
/// </summary>
internal sealed class ListProductsQueryHandler(IProductQueries queries)
    : IQueryHandler<ListProductsQuery, PagedResult<ProductDto>>
{
    public async Task<Result<PagedResult<ProductDto>>> HandleAsync(ListProductsQuery query, CancellationToken cancellationToken)
    {
        var page = await queries.ListAsync(query.Filter, cancellationToken);
        return page;   // PagedResult<ProductDto> → Result<PagedResult<ProductDto>>
    }
}
