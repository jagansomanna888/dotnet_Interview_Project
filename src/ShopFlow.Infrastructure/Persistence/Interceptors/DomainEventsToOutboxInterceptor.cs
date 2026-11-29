using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopFlow.Domain.Common;
using ShopFlow.Infrastructure.Persistence.Outbox;

namespace ShopFlow.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Copies the domain events that aggregates raised (<c>Order.Place()</c> → OrderPlacedDomainEvent …) into
/// <c>OutboxMessages</c> rows <b>inside the same <c>SaveChanges</c></b>, i.e. the same database transaction.
/// That is the "write side" of the Outbox pattern (Handbook §18.6).
/// </summary>
/// <remarks>
/// Result: either the order change AND its event are committed, or neither is. No lost events, no phantom events.
/// The background <c>OutboxProcessor</c> later reads the rows and publishes them (at-least-once delivery).
/// </remarks>
public sealed class DomainEventsToOutboxInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;

        // Find tracked aggregates that have pending events. ToList() because we clear the events afterwards.
        var aggregates = context.ChangeTracker.Entries<AggregateRoot>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        if (aggregates.Count == 0) return;

        var now = timeProvider.GetUtcNow();

        // SelectMany flattens "list of aggregates, each with a list of events" into one list of events (Handbook §5.5).
        var messages = aggregates
            .SelectMany(a => a.DomainEvents)
            .Select(domainEvent => new OutboxMessage
            {
                Type = domainEvent.GetType().FullName!,
                // IMPORTANT: serialize with the RUNTIME type. Serialize<IDomainEvent>(e) would only write the
                // (empty) interface members and the JSON would be "{}".
                Content = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                OccurredOnUtc = now
            })
            .ToList();

        // Adding to the context while it is saving: the new rows are part of THIS SaveChanges → same transaction.
        context.Set<OutboxMessage>().AddRange(messages);

        // Clear so the same event is never written twice if SaveChanges runs again on the same entity.
        foreach (var aggregate in aggregates)
            aggregate.ClearDomainEvents();
    }
}
