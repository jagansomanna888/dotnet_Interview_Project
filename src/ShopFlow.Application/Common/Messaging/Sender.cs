using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using ShopFlow.Application.Abstractions.Messaging;

namespace ShopFlow.Application.Common.Messaging;

/// <summary>
/// The mediator: takes any request, finds the ONE handler for it, wraps the handler in all registered
/// pipeline behaviours and runs the result (Mediator pattern, Handbook §3.7, §18.3).
/// </summary>
/// <remarks>
/// <para><b>The problem it solves.</b> <c>SendAsync&lt;TResponse&gt;(IRequest&lt;TResponse&gt; request)</c> only knows the
/// response type at compile time. The handler we need is <c>IRequestHandler&lt;TRequest, TResponse&gt;</c>, where
/// <c>TRequest</c> is the RUNTIME type of <paramref name="request"/> (e.g. <c>PlaceOrderCommand</c>).
/// C# generics are fixed at compile time, so we must build the closed generic type at runtime with
/// <b>reflection</b> (<c>MakeGenericType</c>, Handbook §10.7).</para>
/// <para><b>Why cache.</b> Reflection is slow. We do it ONCE per request type and keep the created wrapper in a
/// <see cref="ConcurrentDictionary{TKey, TValue}"/> (thread-safe, because one static dictionary is shared by
/// all concurrent HTTP requests, Handbook §4.1, §6.10). After the first call, each request costs one dictionary lookup.</para>
/// <para>Lifetime: <b>scoped</b>. It receives the scoped <see cref="IServiceProvider"/>, so handlers that depend on the
/// scoped repositories / unit of work get the instances of the current HTTP request (Handbook §11.3).</para>
/// </remarks>
internal sealed class Sender(IServiceProvider serviceProvider) : ISender
{
    // static = one cache for the whole process. Key = runtime request type, value = its wrapper.
    private static readonly ConcurrentDictionary<Type, RequestHandlerWrapperBase> Wrappers = new();

    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // GetOrAdd runs the factory only when the key is missing. Under a race two threads may both
        // create a wrapper, but only one is stored; creating a wrapper is cheap and side-effect free, so that is fine.
        // "static" lambda = cannot capture variables, so no hidden allocation (Handbook §5.3).
        var wrapper = (RequestHandlerWrapper<TResponse>)Wrappers.GetOrAdd(request.GetType(), static requestType =>
        {
            // typeof(Impl<,>) is an "open" generic; MakeGenericType closes it, e.g. Impl<PlaceOrderCommand, Result<PlaceOrderResponse>>.
            var wrapperType = typeof(RequestHandlerWrapperImpl<,>).MakeGenericType(requestType, typeof(TResponse));
            return (RequestHandlerWrapperBase)Activator.CreateInstance(wrapperType)!;
        });

        return wrapper.HandleAsync(request, serviceProvider, cancellationToken);
    }
}

/// <summary>Non-generic base so wrappers of different request types can live in ONE dictionary (Handbook §4.3).</summary>
internal abstract class RequestHandlerWrapperBase;

/// <summary>Generic only over the response, which <see cref="Sender"/> knows at compile time.</summary>
internal abstract class RequestHandlerWrapper<TResponse> : RequestHandlerWrapperBase
{
    public abstract Task<TResponse> HandleAsync(IRequest<TResponse> request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

/// <summary>
/// The wrapper for ONE concrete request type. Inside it <typeparamref name="TRequest"/> is a normal compile-time type,
/// so no more reflection is needed: DI lookups and calls are strongly typed.
/// </summary>
internal sealed class RequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
    where TRequest : IRequest<TResponse>   // generic constraint (Handbook §4.3)
{
    public override Task<TResponse> HandleAsync(IRequest<TResponse> request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        // Exactly one handler per request; GetRequiredService throws a clear error if we forgot to register one.
        var handler = serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

        // IEnumerable<T> from DI = every registration, in registration order (Handbook §11.3).
        var behaviors = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>().ToArray();

        // Start with the innermost step (the real handler) and wrap it, last behaviour first.
        // Result: the FIRST registered behaviour ends up OUTERMOST – Chain of Responsibility (Handbook §3.7).
        // (We use a for-loop on an array instead of .Reverse() on purpose: in C# 14 array.Reverse() can bind to the
        //  in-place Span helper and silently reverse the array itself.)
        RequestHandlerDelegate<TResponse> pipeline = () => handler.HandleAsync(typedRequest, cancellationToken);

        for (var i = behaviors.Length - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var next = pipeline;   // closure captures THIS iteration's values (Handbook §5.3 – closures)
            pipeline = () => behavior.HandleAsync(typedRequest, next, cancellationToken);
        }

        return pipeline();
    }
}
