using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Converts a product price with a live exchange rate from an external API (Handbook §16.2, §20.7 "unreliable 3rd party").
/// </summary>
internal sealed class GetProductPriceInCurrencyQueryHandler(
    IProductQueries productQueries,
    IExchangeRateClient exchangeRateClient,
    ICacheService cache) : IQueryHandler<GetProductPriceInCurrencyQuery, ConvertedPriceDto>
{
    // Rates move slowly: caching 30 minutes saves most calls to the (rate-limited, sometimes down) external API.
    private static readonly TimeSpan RateCacheDuration = TimeSpan.FromMinutes(30);

    public async Task<Result<ConvertedPriceDto>> HandleAsync(GetProductPriceInCurrencyQuery query, CancellationToken cancellationToken)
    {
        var product = await productQueries.GetByIdAsync(query.ProductId, cancellationToken);
        if (product is null)
            return Error.NotFound("Product.NotFound", $"Product '{query.ProductId}' was not found.");

        var from = product.Currency.ToUpperInvariant();
        var to = query.TargetCurrency.Trim().ToUpperInvariant();

        decimal rate;
        if (from == to)
        {
            rate = 1m;   // no network call needed
        }
        else
        {
            var key = CacheKeys.ExchangeRate(from, to);

            // decimal? : null means "service unavailable" (nullable value type, Handbook §1.6).
            var cachedRate = await cache.GetOrCreateAsync<decimal?>(
                key,
                async ct => await exchangeRateClient.GetRateAsync(from, to, ct),
                RateCacheDuration,
                cancellationToken);

            if (cachedRate is not { } value)
            {
                // Do NOT leave a failed lookup in the cache for 30 minutes (same null-caching problem as GetProductById).
                await cache.RemoveAsync(key, cancellationToken);

                // ErrorType.Failure → HTTP 500 by the shared mapping; the code tells the client exactly what went wrong.
                return new Error("ExchangeRate.Unavailable", "The exchange-rate service is unavailable. Try again later.", ErrorType.Failure);
            }

            rate = value;
        }

        var converted = decimal.Round(product.Price * rate, 2, MidpointRounding.AwayFromZero);
        return new ConvertedPriceDto(product.Id, product.Price, product.Currency, converted, to, rate);
    }
}
