using FluentValidation;
using ShopFlow.Application.Abstractions.Messaging;
// Both FluentValidation and our own code define a type called "ValidationException". An alias removes the ambiguity.
using AppValidationException = ShopFlow.Application.Common.Exceptions.ValidationException;

namespace ShopFlow.Application.Behaviors;

/// <summary>
/// Pipeline behaviour #2: runs every FluentValidation validator for the request BEFORE the handler runs
/// (Handbook §12.5, §18.3). Handlers can then assume their input is well-formed.
/// </summary>
/// <remarks>
/// <para>Input validation fails often and predictably, but we still THROW here (instead of returning a Result)
/// because the behaviour is generic: it cannot build a <c>TResponse</c> of unknown type without reflection.
/// The API maps <see cref="AppValidationException"/> to HTTP 400 + ValidationProblemDetails (Handbook §12.8).</para>
/// <para>Business rules that need the database (e.g. "email already exists") are NOT validators; they live in the handler
/// and return a <c>Result</c>.</para>
/// </remarks>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // No validator registered for this request → skip. "Any" on an array/list is cheap (Handbook §5.6).
        var validatorList = validators as IReadOnlyCollection<IValidator<TRequest>> ?? validators.ToList();
        if (validatorList.Count == 0)
            return await next();

        var context = new ValidationContext<TRequest>(request);

        // Validators are independent of each other, so run them concurrently (Handbook §6.4).
        var results = await Task.WhenAll(validatorList.Select(v => v.ValidateAsync(context, cancellationToken)));

        var failures = results
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .ToList();

        if (failures.Count == 0)
            return await next();

        // Group messages by property: { "Email": ["Email is required.", "..."], "Password": [...] }
        // This is the exact shape ValidationProblemDetails expects (Handbook §12.8).
        var errors = failures
            .GroupBy(f => f.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

        throw new AppValidationException(errors);
    }
}
