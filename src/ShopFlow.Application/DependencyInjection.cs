using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Behaviors;
using ShopFlow.Application.Common.Messaging;
using ShopFlow.Application.Discounts;

namespace ShopFlow.Application;

/// <summary>
/// The single entry point the API calls to register everything of the Application layer: <c>services.AddApplication()</c>
/// (extension method, Handbook §5.4, §11.1). Each layer owns its own registrations, so Program.cs stays short.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        // TimeProvider is the built-in clock abstraction (.NET 8). TryAdd = "only if nobody registered one yet",
        // so tests can replace it with FakeTimeProvider (Handbook §17.2).
        services.TryAddSingleton(TimeProvider.System);

        // ---- Mediator ----
        // Scoped: the sender hands the CURRENT request's scope to handlers, which depend on scoped services (Handbook §11.3).
        services.AddScoped<ISender, Sender>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // ---- Discounts: stateless and immutable → one shared instance (Handbook §3.2, §11.3) ----
        services.AddSingleton<IDiscountPolicyFactory, DiscountPolicyFactory>();

        // ---- Pipeline behaviours ----
        // OPEN generics: LoggingBehavior<,> is registered once and the container builds the closed version for every request type.
        // Order matters: the first registered is the OUTERMOST (Logging → Validation → Performance → handler), Handbook §18.3.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));

        // ---- FluentValidation: finds every AbstractValidator<T> in this assembly ----
        // includeInternalTypes: our validators are "internal sealed" (Handbook §2.7); by default only public ones are scanned.
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // ---- Handlers: assembly scanning with reflection (Handbook §10.7) ----
        // This is what Scrutor / MediatR's AddMediatR do for you. We look at every concrete class in the assembly and register it
        // under each IRequestHandler<,> / IDomainEventHandler<> interface it implements.
        // GetInterfaces() returns ALL interfaces including inherited ones, so ICommandHandler<X,Y> brings IRequestHandler<X, Result<Y>> with it.
        RegisterHandlers(services, assembly);

        return services;
    }

    private static void RegisterHandlers(IServiceCollection services, System.Reflection.Assembly assembly)
    {
        // typeof(Foo<,>) = the "open" generic type definition (without type arguments).
        Type[] handlerInterfaces = [typeof(IRequestHandler<,>), typeof(IDomainEventHandler<>)];

        var concreteTypes = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

        foreach (var type in concreteTypes)
        {
            foreach (var implemented in type.GetInterfaces())
            {
                if (implemented.IsGenericType && handlerInterfaces.Contains(implemented.GetGenericTypeDefinition()))
                {
                    // Scoped = one handler instance per HTTP request / per outbox message scope. Handlers depend on the
                    // scoped unit of work and repositories, so they cannot be singletons (captive dependency, Handbook §7.5, §11.3).
                    // AddScoped (not TryAdd) on purpose: several classes may handle the same EVENT, and the dispatcher resolves them all.
                    services.AddScoped(implemented, type);
                }
            }
        }
    }
}
