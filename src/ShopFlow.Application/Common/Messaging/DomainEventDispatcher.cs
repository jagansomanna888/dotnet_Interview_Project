using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Common.Messaging;

/// <summary>
/// Finds every <see cref="IDomainEventHandler{TEvent}"/> for the RUNTIME type of an event and runs them one after another
/// (Observer pattern, Handbook §3.7). Called by the outbox background worker (Handbook §18.6).
/// </summary>
/// <remarks>
/// Same reflection + cache technique as <see cref="Sender"/> (Handbook §10.7, §4.1): the outbox only gives us an
/// <see cref="IDomainEvent"/>, but DI needs the closed type <c>IEnumerable&lt;IDomainEventHandler&lt;OrderPaidDomainEvent&gt;&gt;</c>.
/// <para>Handlers run sequentially. If one throws, the exception bubbles up, the outbox marks the message as failed and
/// retries it later. Delivery is therefore <b>at least once</b>, so handlers should tolerate being run twice
/// (idempotent consumers, Handbook §18.6).</para>
/// </remarks>
internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, DomainEventHandlerWrapper> Wrappers = new();

    public Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var wrapper = Wrappers.GetOrAdd(domainEvent.GetType(), static eventType =>
        {
            var wrapperType = typeof(DomainEventHandlerWrapperImpl<>).MakeGenericType(eventType);
            return (DomainEventHandlerWrapper)Activator.CreateInstance(wrapperType)!;
        });

        return wrapper.DispatchAsync(domainEvent, serviceProvider, cancellationToken);
    }
}

internal abstract class DomainEventHandlerWrapper
{
    public abstract Task DispatchAsync(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal sealed class DomainEventHandlerWrapperImpl<TEvent> : DomainEventHandlerWrapper
    where TEvent : IDomainEvent
{
    public override async Task DispatchAsync(IDomainEvent domainEvent, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var typedEvent = (TEvent)domainEvent;

        // ZERO handlers is fine: GetServices returns an empty sequence (an event nobody listens to is not an error).
        var handlers = serviceProvider.GetServices<IDomainEventHandler<TEvent>>();

        foreach (var handler in handlers)
        {
            // await inside a loop = sequential (Handbook §6.1). Parallel (Task.WhenAll) would be faster but
            // makes failures and ordering harder to reason about (Handbook §6.4).
            await handler.HandleAsync(typedEvent, cancellationToken);
        }
    }
}
