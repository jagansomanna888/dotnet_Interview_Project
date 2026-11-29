using ShopFlow.Domain.Common;

namespace ShopFlow.Domain.Orders;

/// <summary>The life cycle of an order. Stored as a string in the DB (value conversion, Handbook §14.9).</summary>
public enum OrderStatus
{
    Pending = 0,
    Paid = 1,
    Shipped = 2,
    Delivered = 3,
    Cancelled = 4
}

// Domain events are small immutable records (Handbook §9.3).
// They are written to the outbox table in the SAME transaction as the order change,
// then published by a background worker (Outbox pattern, Handbook §18.6).

public sealed record OrderPlacedDomainEvent(Guid OrderId, string OrderNumber, Guid CustomerId, decimal Total, string Currency) : IDomainEvent;

public sealed record OrderPaidDomainEvent(Guid OrderId, string OrderNumber, string PaymentReference) : IDomainEvent;

public sealed record OrderShippedDomainEvent(Guid OrderId, string OrderNumber, DateTimeOffset ShippedAtUtc) : IDomainEvent;

public sealed record OrderCancelledDomainEvent(Guid OrderId, string OrderNumber, string Reason) : IDomainEvent;
