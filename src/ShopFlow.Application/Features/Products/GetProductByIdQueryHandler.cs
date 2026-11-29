using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Reads one product through the cache (cache-aside, Handbook §16.1).
/// </summary>
internal sealed class GetProductByIdQueryHandler(IProductQueries queries, ICacheService cache)
    : IQueryHandler<GetProductByIdQuery, ProductDto>
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<Result<ProductDto>> HandleAsync(GetProductByIdQuery query, CancellationToken cancellationToken)
    {
        var key = CacheKeys.Product(query.ProductId);

        // GetOrCreate: cache hit → return it. Miss → run the lambda ONCE (even if 100 requests miss at the same
        // moment: stampede protection, Handbook §16.1) and store the result for 5 minutes.
        var product = await cache.GetOrCreateAsync<ProductDto?>(
            key,
            async ct => await queries.GetByIdAsync(query.ProductId, ct),
            CacheDuration,
            cancellationToken);

        if (product is null)
        {
            // THE NULL-CACHING PROBLEM: ICacheService has no "do not cache this" option, so a missing product
            // would be cached as null for 5 minutes. If an admin then creates it, readers would still get 404.
            // Fix: evict the null entry right away. (Alternative: cache a sentinel "NotFound" object with a short expiry;
            // that "negative caching" protects the DB from repeated lookups of ids that never exist.)
            await cache.RemoveAsync(key, cancellationToken);
            return Error.NotFound("Product.NotFound", $"Product '{query.ProductId}' was not found.");
        }

        return product;
    }
}
