using ShopFlow.Domain.Common;
using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.Products;

/// <summary>
/// A product in the catalogue.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><b>Soft delete</b> via <see cref="ISoftDeletable"/> (Handbook §14.9).</item>
/// <item><b>Optimistic concurrency</b> via <see cref="RowVersion"/>: if two admins edit the stock at the
/// same time, the second save fails with <c>DbUpdateConcurrencyException</c> → HTTP 409 (Handbook §14.7, §20.3).</item>
/// <item><b>Business rules live in the entity</b>: <see cref="RemoveStock"/> refuses to go below zero.</item>
/// </list>
/// </remarks>
public sealed class Product : AggregateRoot, IAuditableEntity, ISoftDeletable
{
    /// <summary>When stock falls to this level we raise <see cref="ProductStockLowDomainEvent"/>.</summary>
    public const int LowStockThreshold = 5;

    private Product() { }

    public string Name { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public Money Price { get; private set; }
    public int StockQuantity { get; private set; }

    /// <summary>SQL Server <c>rowversion</c> column – changes automatically on every UPDATE.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public string? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }

    public static Product Create(string name, string sku, string category, Money price, int initialStock, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegative(initialStock);

        return new Product
        {
            Name = name.Trim(),
            Sku = sku.Trim().ToUpperInvariant(),
            Category = category.Trim(),
            Price = price,
            StockQuantity = initialStock,
            Description = description
        };
    }

    public void ChangePrice(Money newPrice)
    {
        if (newPrice.Amount <= 0)
            throw new BusinessRuleException("Price must be greater than zero.");
        Price = newPrice;
    }

    public void AddStock(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        StockQuantity += quantity;
    }

    /// <summary>Called when an order is placed. Throws if there is not enough stock.</summary>
    public void RemoveStock(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (quantity > StockQuantity)
            throw new BusinessRuleException($"Only {StockQuantity} unit(s) of '{Name}' left in stock.");

        StockQuantity -= quantity;

        if (StockQuantity <= LowStockThreshold)
            Raise(new ProductStockLowDomainEvent(Id, Sku, StockQuantity));
    }
}

/// <summary>Raised when stock is running low – a handler emails the purchasing team.</summary>
public sealed record ProductStockLowDomainEvent(Guid ProductId, string Sku, int RemainingStock) : IDomainEvent;
