namespace ShopFlow.Domain.Common;

/// <summary>
/// Marker interface for domain events. Events are immutable <c>record</c>s
/// (value equality + no setters, Handbook §2.1 / §9.3).
/// </summary>
/// <remarks>
/// An interface with no members is called a "marker interface".
/// It lets us write generic code like <c>IDomainEventHandler&lt;TEvent&gt; where TEvent : IDomainEvent</c>
/// (generic constraint, Handbook §4.3).
/// The time the event happened is stored by the outbox when it is saved.
/// </remarks>
public interface IDomainEvent;
