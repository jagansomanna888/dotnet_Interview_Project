using ShopFlow.Application.Features;

namespace ShopFlow.Api.Contracts;

// =====================================================================================
//  Request/response bodies that exist only at the HTTP boundary.
//  Why separate from commands? Route values (the order id) come from the URL, not the body, so the body
//  record holds only what the client may send. Never bind request JSON to entities (mass assignment, Handbook §13.5).
// =====================================================================================

public sealed record UpdatePriceRequest(decimal NewPrice, string RowVersion);

public sealed record AdjustStockRequest(int Quantity);

public sealed record PlaceOrderRequest(IReadOnlyList<PlaceOrderItem> Items, AddressDto ShippingAddress, string? DiscountCode);

public sealed record PayOrderRequest(string Provider);

public sealed record CancelOrderRequest(string Reason);

/// <summary>
/// Version 2 of the product response: adds two computed fields. Adding fields is non-breaking, but v2 also lets us
/// change behaviour safely for new clients while v1 clients keep working (Handbook §12.9).
/// </summary>
public sealed record ProductV2Response(
    Guid Id, string Name, string Sku, string Category, string? Description,
    decimal Price, string Currency, int StockQuantity, string RowVersion,
    bool InStock, string DisplayPrice);
