using ShopFlow.Domain.Common;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.Orders;

/// <summary>
/// One line of an order. It is NOT an aggregate root: it is only created and changed through
/// <see cref="Order"/>. That keeps all order rules (status checks, totals) in one place.
/// </summary>
/// <remarks>
/// We copy the product name and price at the time of ordering ("snapshot"),
/// so later price changes do not change old invoices.
/// </remarks>
public sealed class OrderItem : Entity
{
    private OrderItem() { }

    internal OrderItem(Guid orderId, Guid productId, string productName, Money unitPrice, int quantity)
    {
        OrderId = orderId;
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public Money UnitPrice { get; private set; }
    public int Quantity { get; private set; }

    /// <summary>Computed, not stored. Uses the Money * int operator.</summary>
    public Money LineTotal => UnitPrice * Quantity;

    // "internal" = only code in the Domain assembly (i.e. Order) can call this (Handbook §2.7).
    internal void IncreaseQuantity(int extra) => Quantity += extra;
}
