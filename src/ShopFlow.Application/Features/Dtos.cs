namespace ShopFlow.Application.Features;

// =====================================================================================
//  DTOs (Data Transfer Objects) – what the API sends and receives.
//
//  * They are immutable positional RECORDS (Handbook §2.1, §9.3).
//  * We NEVER return EF entities from the API: entities hold internal state
//    (password hashes, row versions) and binding requests directly to entities
//    allows "mass assignment" attacks (Handbook §13.5).
// =====================================================================================

// ---------------------------------------------------------------- Auth
public sealed record UserDto(Guid Id, string Email, string FullName, string Role, string Region);

public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAtUtc, string RefreshToken, UserDto User);

// ---------------------------------------------------------------- Products
/// <param name="RowVersion">Base64 of the SQL rowversion. Clients send it back when updating (optimistic concurrency).</param>
public sealed record ProductDto(
    Guid Id, string Name, string Sku, string Category, string? Description,
    decimal Price, string Currency, int StockQuantity, string RowVersion);

/// <summary>Filtering, sorting and paging options for the product list.</summary>
public sealed record ProductFilter(
    string? Search = null,
    string? Category = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    string SortBy = "name",        // name | price | stock
    bool Descending = false,
    int Page = 1,
    int PageSize = 20);

public sealed record ConvertedPriceDto(
    Guid ProductId, decimal OriginalPrice, string OriginalCurrency,
    decimal ConvertedPrice, string TargetCurrency, decimal Rate);

// ---------------------------------------------------------------- Orders
public sealed record AddressDto(string Line1, string City, string State, string PostalCode, string Country);

public sealed record OrderItemDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderSummaryDto(
    Guid Id, string OrderNumber, Guid CustomerId, string Status, string Region,
    decimal Total, string Currency, int ItemCount, DateTimeOffset CreatedAtUtc, DateTimeOffset? PlacedAtUtc);

public sealed record OrderDetailsDto(
    Guid Id, string OrderNumber, Guid CustomerId, string Status, string Region,
    AddressDto ShippingAddress,
    IReadOnlyList<OrderItemDto> Items,
    decimal Subtotal, string? DiscountCode, decimal DiscountAmount, decimal Total, string Currency,
    string? PaymentReference, string? CancellationReason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? PlacedAtUtc, DateTimeOffset? PaidAtUtc,
    DateTimeOffset? ShippedAtUtc, DateTimeOffset? CancelledAtUtc);

public sealed record OrderSearchCriteria(
    Guid? CustomerId = null,
    string? Status = null,
    string? Region = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Page = 1,
    int PageSize = 20);

public sealed record PlaceOrderItem(Guid ProductId, int Quantity);

public sealed record PlaceOrderResponse(Guid OrderId, string OrderNumber, decimal Total, string Currency);

public sealed record PaymentReceiptDto(Guid OrderId, string PaymentReference, decimal Amount, string Currency, string Provider);

// ---------------------------------------------------------------- Reports (read with Dapper)
public sealed record SalesByRegionDto(string Region, int OrderCount, decimal Revenue);

public sealed record TopCustomerDto(Guid CustomerId, string FullName, string Email, int OrderCount, decimal TotalSpent, int Rank);

public sealed record MonthlyRevenueDto(int Year, int Month, decimal Revenue, decimal RunningTotal);
