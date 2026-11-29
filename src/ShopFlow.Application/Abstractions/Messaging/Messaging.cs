using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Abstractions.Messaging;

// =====================================================================================
//  A tiny, hand-written "mediator" for CQRS (Handbook §18.3).
//
//  Why not MediatR? MediatR moved to a commercial licence in 2025. Writing the ~100 lines
//  ourselves shows EXACTLY how a mediator works – a common interview follow-up:
//  "How would you implement MediatR yourself?"
//
//  Flow:  Controller ──SendAsync(command)──▶ ISender ──▶ pipeline behaviours ──▶ handler
// =====================================================================================

/// <summary>Any request that produces a <typeparamref name="TResponse"/>. Marker interface.</summary>
public interface IRequest<TResponse>;

/// <summary>A COMMAND changes data and returns only success/failure.</summary>
public interface ICommand : IRequest<Result>;

/// <summary>A COMMAND that also returns a value, e.g. the id of the created order.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

/// <summary>A QUERY only reads data. It must never change anything.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

/// <summary>
/// Handles one request type. Exactly ONE handler exists per request.
/// <c>in TRequest</c> = contravariance (Handbook §4.4).
/// </summary>
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

// Friendly aliases so handler declarations read naturally.
public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;

/// <summary>The "rest of the pipeline". A delegate = a variable that holds a method (Handbook §5.1).</summary>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>
/// Code that runs AROUND every handler: logging, validation, timing.
/// Same idea as ASP.NET Core middleware, but for use cases (Chain of Responsibility, Handbook §3.7).
/// </summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}

/// <summary>What controllers inject. Finds the right handler and runs the pipeline.</summary>
public interface ISender
{
    Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

/// <summary>Reacts to a domain event. MANY handlers may exist for one event (Observer pattern, Handbook §3.7).</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

/// <summary>Finds and runs all handlers for a domain event. Used by the outbox worker.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
