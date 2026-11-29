using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Behaviors;
using ShopFlow.Application.Common.Messaging;
using ShopFlow.Application.Features.Orders;
using ShopFlow.Domain.Common;
// FluentValidation also has a ValidationException, so we alias OUR type to avoid the clash.
using AppValidationException = ShopFlow.Application.Common.Exceptions.ValidationException;

namespace ShopFlow.Application.UnitTests;

// ---- Tiny request/handler/behaviour types that exist ONLY for these tests ----
// AddApplication() scans the Application assembly only, so test types are wired up by hand below.

internal sealed record PingRequest(string Name) : IRequest<string>;

internal sealed class PingRequestValidator : AbstractValidator<PingRequest>
{
    public PingRequestValidator() => RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
}

internal sealed class PingHandler(List<string> log) : IRequestHandler<PingRequest, string>
{
    public Task<string> HandleAsync(PingRequest request, CancellationToken cancellationToken)
    {
        log.Add("handler");
        return Task.FromResult($"pong {request.Name}");
    }
}

/// <summary>A behaviour that writes "name:before" / "name:after" to a shared list, so a test can see the execution order.</summary>
internal sealed class RecordingBehavior(string name, List<string> log) : IPipelineBehavior<PingRequest, string>
{
    public async Task<string> HandleAsync(PingRequest request, RequestHandlerDelegate<string> next, CancellationToken cancellationToken)
    {
        log.Add($"{name}:before");
        var response = await next();
        log.Add($"{name}:after");
        return response;
    }
}

/// <summary>
/// A minimal <see cref="IServiceProvider"/> backed by a dictionary. We use it instead of a full DI container because the
/// unit-test project must stay free of extra packages; the <see cref="Sender"/> only needs GetService(Type).
/// </summary>
internal sealed class FakeServiceProvider : IServiceProvider
{
    private readonly Dictionary<Type, object> _services = [];

    public FakeServiceProvider Add<TService>(TService instance) where TService : notnull
    {
        _services[typeof(TService)] = instance;
        return this;
    }

    public object? GetService(Type serviceType) => _services.GetValueOrDefault(serviceType);
}

/// <summary>
/// Concept: <b>the mediator pipeline</b> (Chain of Responsibility, Handbook §3.7, §18.3). We test the real <see cref="Sender"/>
/// and the real <see cref="ValidationBehavior{TRequest, TResponse}"/>, with small fakes around them.
/// </summary>
public class SenderPipelineTests
{
    private static Sender CreateSender(List<string> log, bool withValidation, params IPipelineBehavior<PingRequest, string>[] extraBehaviors)
    {
        // Registration order = execution order: the FIRST behaviour is the OUTERMOST (Handbook §18.3).
        var behaviors = new List<IPipelineBehavior<PingRequest, string>>();
        if (withValidation)
            behaviors.Add(new ValidationBehavior<PingRequest, string>([new PingRequestValidator()]));
        behaviors.AddRange(extraBehaviors);

        var provider = new FakeServiceProvider()
            .Add<IRequestHandler<PingRequest, string>>(new PingHandler(log))
            // GetServices<T>() asks the container for IEnumerable<T>; an array is an IEnumerable<T>.
            .Add<IEnumerable<IPipelineBehavior<PingRequest, string>>>(behaviors.ToArray());

        return new Sender(provider);
    }

    [Fact]
    public async Task SendAsync_NoBehaviors_CallsHandlerAndReturnsItsResponse()
    {
        // Arrange
        var log = new List<string>();
        var sender = CreateSender(log, withValidation: false);

        // Act
        var response = await sender.SendAsync(new PingRequest("Jagan"));

        // Assert
        Assert.Equal("pong Jagan", response);
        Assert.Equal(new[] { "handler" }, log);
    }

    [Fact]
    public async Task SendAsync_MultipleBehaviors_RunInRegistrationOrderAroundHandler()
    {
        // Arrange
        var log = new List<string>();
        var sender = CreateSender(log, withValidation: false,
            new RecordingBehavior("outer", log), new RecordingBehavior("inner", log));

        // Act
        await sender.SendAsync(new PingRequest("x"));

        // Assert – like onion layers: the first behaviour starts first and finishes last.
        Assert.Equal(
            new[] { "outer:before", "inner:before", "handler", "inner:after", "outer:after" },
            log);
    }

    [Fact]
    public async Task SendAsync_InvalidRequest_ValidationBehaviorThrowsAndHandlerIsNotCalled()
    {
        // Arrange – Name is empty, so PingRequestValidator fails.
        var log = new List<string>();
        var sender = CreateSender(log, withValidation: true, new RecordingBehavior("after-validation", log));

        // Act
        var exception = await Assert.ThrowsAsync<AppValidationException>(() => sender.SendAsync(new PingRequest("")));

        // Assert – errors are grouped by property name (the shape of ValidationProblemDetails, Handbook §12.8) ...
        Assert.True(exception.Errors.TryGetValue("Name", out var messages));
        Assert.Equal(new[] { "Name is required." }, messages);

        // ... and nothing after the validation step ran – not the next behaviour, not the handler.
        Assert.Empty(log);
    }

    [Fact]
    public async Task SendAsync_ValidRequest_ValidationBehaviorLetsRequestThrough()
    {
        // Arrange
        var log = new List<string>();
        var sender = CreateSender(log, withValidation: true);

        // Act
        var response = await sender.SendAsync(new PingRequest("ok"));

        // Assert
        Assert.Equal("pong ok", response);
    }

    [Fact]
    public async Task SendAsync_NoHandlerRegistered_ThrowsInvalidOperationException()
    {
        // Arrange – an empty provider: we "forgot" to register the handler.
        var sender = new Sender(new FakeServiceProvider());

        // Act + Assert – GetRequiredService gives a clear error instead of a NullReferenceException later.
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(new PingRequest("x")));
    }

    [Fact]
    public async Task ValidationBehavior_PlaceOrderCommandWithNoItems_ThrowsWithErrorOnItems()
    {
        // Arrange – the REAL PlaceOrderCommandValidator, called directly through the behaviour.
        var behavior = new ValidationBehavior<PlaceOrderCommand, Result<ShopFlow.Application.Features.PlaceOrderResponse>>(
            [new PlaceOrderCommandValidator()]);
        var command = new PlaceOrderCommand(
            [], new ShopFlow.Application.Features.AddressDto("12 MG Road", "Bengaluru", "KA", "560001", "IN"), null);

        // Act
        var exception = await Assert.ThrowsAsync<AppValidationException>(() =>
            behavior.HandleAsync(command, () => throw new InvalidOperationException("handler must not run"), CancellationToken.None));

        // Assert
        Assert.True(exception.Errors.ContainsKey("Items"));
    }
}

/// <summary>
/// Concept: <b>testing the composition root</b>. We do not build a container (that would need another package); we inspect the
/// <see cref="ServiceDescriptor"/> list that <c>AddApplication()</c> produces. This catches "forgot to register" mistakes quickly (Handbook §11.1).
/// </summary>
public class AddApplicationRegistrationTests
{
    private static ServiceCollection Registered()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        return services;
    }

    [Fact]
    public void AddApplication_RegistersSenderAndDiscountFactoryWithExpectedLifetimes()
    {
        var services = Registered();

        var sender = Assert.Single(services, d => d.ServiceType == typeof(ISender));
        Assert.Equal(ServiceLifetime.Scoped, sender.Lifetime);   // needs the scoped services of the current request

        var factory = Assert.Single(services, d => d.ServiceType == typeof(ShopFlow.Application.Abstractions.Services.IDiscountPolicyFactory));
        Assert.Equal(ServiceLifetime.Singleton, factory.Lifetime);   // stateless → one shared instance
    }

    [Fact]
    public void AddApplication_ScansAssemblyAndRegistersHandlerForPlaceOrderCommand()
    {
        var services = Registered();

        var handler = Assert.Single(services, d =>
            d.ServiceType == typeof(IRequestHandler<PlaceOrderCommand, Result<ShopFlow.Application.Features.PlaceOrderResponse>>));
        Assert.Equal(typeof(PlaceOrderCommandHandler), handler.ImplementationType);
    }

    [Fact]
    public void AddApplication_RegistersPipelineBehaviorsInOuterToInnerOrder()
    {
        var services = Registered();

        var behaviorTypes = services
            .Where(d => d.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(d => d.ImplementationType)
            .ToArray();

        Assert.Equal(
            new[] { typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>), typeof(PerformanceBehavior<,>) },
            behaviorTypes);
    }

    [Fact]
    public void AddApplication_RegistersValidatorsIncludingInternalOnes()
    {
        var services = Registered();

        Assert.Contains(services, d => d.ServiceType == typeof(IValidator<PlaceOrderCommand>));
    }
}
