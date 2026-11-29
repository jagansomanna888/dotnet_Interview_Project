using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Common;

namespace ShopFlow.Application.Features.Products;

// Product use cases. Commands change data; queries only read (CQRS, Handbook §18.3).

public sealed record CreateProductCommand(
    string Name, string Sku, string Category, decimal Price, string Currency, int InitialStock, string? Description)
    : ICommand<Guid>;

/// <param name="RowVersion">Base64 RowVersion the client last saw – enables optimistic concurrency (Handbook §14.7).</param>
public sealed record UpdateProductPriceCommand(Guid ProductId, decimal NewPrice, string RowVersion) : ICommand;

/// <param name="Quantity">Positive = add stock, negative = remove stock.</param>
public sealed record AdjustStockCommand(Guid ProductId, int Quantity) : ICommand;

/// <summary>Soft delete (Handbook §14.9).</summary>
public sealed record DeleteProductCommand(Guid ProductId) : ICommand;

/// <summary>Cached for a few minutes (cache-aside, Handbook §16.1).</summary>
public sealed record GetProductByIdQuery(Guid ProductId) : IQuery<ProductDto>;

public sealed record ListProductsQuery(ProductFilter Filter) : IQuery<PagedResult<ProductDto>>;

/// <summary>Uses the external exchange-rate API through a resilient typed HttpClient (Handbook §16.2).</summary>
public sealed record GetProductPriceInCurrencyQuery(Guid ProductId, string TargetCurrency) : IQuery<ConvertedPriceDto>;
