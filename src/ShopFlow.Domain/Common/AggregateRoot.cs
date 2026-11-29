namespace ShopFlow.Domain.Common;

/// <summary>
/// An aggregate root is the "entry point" entity of a group of objects that change together.
/// Example: <c>Order</c> is the root; its <c>OrderItem</c>s are only changed through the Order.
/// </summary>
/// <remarks>
/// The root collects <b>domain events</b> ("OrderPlaced", "OrderPaid").
/// Infrastructure saves them to an OUTBOX table in the same database transaction
/// as the business change, and a background worker publishes them later.
/// That is the Outbox pattern (Handbook §18.6).
/// </remarks>
public abstract class AggregateRoot : Entity
{
    // Private list + read-only view = encapsulation (Handbook §2.2).
    private readonly List<IDomainEvent> _domainEvents = [];   // collection expression, C# 12 (Handbook §9.6)

    /// <summary>Events raised since the entity was loaded. Read-only to the outside world.</summary>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Child classes call this when something important happens.</summary>
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    /// <summary>Called by infrastructure after the events were stored in the outbox.</summary>
    public void ClearDomainEvents() => _domainEvents.Clear();
}
