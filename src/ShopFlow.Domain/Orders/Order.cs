using ShopFlow.Domain.Common;
using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.Orders.Discounts;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.Orders;

/// <summary>
/// The Order aggregate root – the heart of the domain.
/// </summary>
/// <remarks>
/// <para><b>Rich domain model:</b> the business rules live HERE, not in controllers or services.
/// You cannot create an inconsistent order because every change goes through a method that checks the rules.</para>
/// <para>Life cycle (a small state machine):</para>
/// <code>
/// Create → AddItem (many) → Place → MarkAsPaid → Ship → Deliver
///                               └────────→ Cancel (only before shipping)
/// </code>
/// <para>Concepts: encapsulation (§2.2), private collection exposed as IReadOnlyCollection (§4.2),
/// LINQ (§5.5), pattern matching on enums (§9.2), optimistic concurrency (§14.7), domain events (§18.6).</para>
/// </remarks>
public sealed class Order : AggregateRoot, IAuditableEntity
{
    // The list is private; outside code sees a read-only view and cannot do order.Items.Add(...).
    private readonly List<OrderItem> _items = [];

    private Order() { }   // for EF Core

    public string OrderNumber { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public Address ShippingAddress { get; private set; } = null!;

    /// <summary>Sales region, used by the "SameRegion" authorization policy (Handbook §13.3).</summary>
    public string Region { get; private set; } = string.Empty;
    public string Currency { get; private set; } = Money.DefaultCurrency;

    public Money Subtotal { get; private set; }
    public string? DiscountCode { get; private set; }
    public Money DiscountAmount { get; private set; }
    public Money Total { get; private set; }

    public string? PaymentReference { get; private set; }
    public string? CancellationReason { get; private set; }

    public DateTimeOffset? PlacedAtUtc { get; private set; }
    public DateTimeOffset? PaidAtUtc { get; private set; }
    public DateTimeOffset? ShippedAtUtc { get; private set; }
    public DateTimeOffset? DeliveredAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }

    /// <summary>Concurrency token: two people shipping/cancelling at once → second one gets 409.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public string? ModifiedBy { get; set; }

    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    /// <summary>Has the customer confirmed the order? Items cannot change after this.</summary>
    public bool IsPlaced => PlacedAtUtc is not null;

    // ------------------------------------------------------------------ creation

    /// <summary>Factory method – creates an empty pending order.</summary>
    /// <param name="nowUtc">Passed in (from <c>TimeProvider</c>) so tests can control time (Handbook §17.2).</param>
    public static Order Create(Guid customerId, Address shippingAddress, string region, DateTimeOffset nowUtc,
        string currency = Money.DefaultCurrency)
    {
        if (customerId == Guid.Empty) throw new ArgumentException("Customer is required.", nameof(customerId));
        ArgumentNullException.ThrowIfNull(shippingAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(region);

        var order = new Order
        {
            CustomerId = customerId,
            ShippingAddress = shippingAddress,
            Region = region,
            Currency = currency.ToUpperInvariant(),
            Subtotal = Money.Zero(currency),
            DiscountAmount = Money.Zero(currency),
            Total = Money.Zero(currency)
        };

        // Readable, sortable order number. Span-free here; see samples for Span<T> parsing (Handbook §7.6).
        order.OrderNumber = $"ORD-{nowUtc:yyyyMMdd}-{order.Id.ToString("N")[^8..].ToUpperInvariant()}";
        return order;
    }

    // ------------------------------------------------------------------ items

    /// <summary>Adds a product line. Adding the same product twice increases the quantity.</summary>
    public void AddItem(Guid productId, string productName, Money unitPrice, int quantity)
    {
        EnsureEditable();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, 100);

        if (!string.Equals(unitPrice.Currency, Currency, StringComparison.Ordinal))
            throw new BusinessRuleException($"Order currency is {Currency} but the product is priced in {unitPrice.Currency}.");

        // LINQ FirstOrDefault returns null when nothing matches (Handbook §5.5).
        var existing = _items.FirstOrDefault(i => i.ProductId == productId);
        if (existing is not null)
            existing.IncreaseQuantity(quantity);
        else
            _items.Add(new OrderItem(Id, productId, productName, unitPrice, quantity));

        RecalculateTotals();
    }

    /// <summary>Applies a discount strategy. The order does not care WHICH strategy it is (polymorphism).</summary>
    public void ApplyDiscount(DiscountPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        EnsureEditable();

        DiscountCode = policy is NoDiscount ? null : policy.Code;   // type pattern (Handbook §9.2)
        DiscountAmount = policy.Calculate(Subtotal);
        RecalculateTotals();
    }

    // ------------------------------------------------------------------ state transitions

    /// <summary>The customer confirms the order. Raises <see cref="OrderPlacedDomainEvent"/>.</summary>
    public void Place(DateTimeOffset nowUtc)
    {
        EnsureEditable();
        if (_items.Count == 0)
            throw new BusinessRuleException("An order must contain at least one item.");

        PlacedAtUtc = nowUtc;
        Raise(new OrderPlacedDomainEvent(Id, OrderNumber, CustomerId, Total.Amount, Currency));
    }

    /// <summary>
    /// Marks the order as paid. <b>Idempotent</b>: calling it again with the same payment reference
    /// does nothing, so a retried HTTP request cannot pay twice (Handbook §12.1, §20.4).
    /// </summary>
    public void MarkAsPaid(string paymentReference, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(paymentReference);

        if (Status == OrderStatus.Paid && PaymentReference == paymentReference)
            return;   // same payment seen again – nothing to do

        if (!IsPlaced || Status != OrderStatus.Pending)
            throw new BusinessRuleException($"Only placed, pending orders can be paid. Current status: {Status}.");

        Status = OrderStatus.Paid;
        PaymentReference = paymentReference;
        PaidAtUtc = nowUtc;
        Raise(new OrderPaidDomainEvent(Id, OrderNumber, paymentReference));
    }

    public void Ship(DateTimeOffset nowUtc)
    {
        if (Status != OrderStatus.Paid)
            throw new BusinessRuleException($"Only paid orders can be shipped. Current status: {Status}.");

        Status = OrderStatus.Shipped;
        ShippedAtUtc = nowUtc;
        Raise(new OrderShippedDomainEvent(Id, OrderNumber, nowUtc));
    }

    public void MarkDelivered(DateTimeOffset nowUtc)
    {
        if (Status != OrderStatus.Shipped)
            throw new BusinessRuleException("Only shipped orders can be delivered.");

        Status = OrderStatus.Delivered;
        DeliveredAtUtc = nowUtc;
    }

    public void Cancel(string reason, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        // Switch expression on an enum with "or" patterns (Handbook §9.2).
        var canCancel = Status switch
        {
            OrderStatus.Pending or OrderStatus.Paid => true,
            _ => false
        };
        if (!canCancel)
            throw new BusinessRuleException($"An order that is {Status} cannot be cancelled.");

        Status = OrderStatus.Cancelled;
        CancellationReason = reason;
        CancelledAtUtc = nowUtc;
        Raise(new OrderCancelledDomainEvent(Id, OrderNumber, reason));
    }

    // ------------------------------------------------------------------ helpers

    private void EnsureEditable()
    {
        if (IsPlaced || Status != OrderStatus.Pending)
            throw new BusinessRuleException("The order has already been placed and can no longer be changed.");
    }

    private void RecalculateTotals()
    {
        // Aggregate = LINQ "fold". Starts at zero and adds each line total.
        Subtotal = _items.Aggregate(Money.Zero(Currency), (sum, item) => sum + item.LineTotal);

        // A discount can never exceed the subtotal.
        if (DiscountAmount.Amount > Subtotal.Amount)
            DiscountAmount = Subtotal;

        Total = Subtotal - DiscountAmount;
    }
}
