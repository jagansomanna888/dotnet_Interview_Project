namespace ShopFlow.Application.Common.Exceptions;

/// <summary>
/// Thrown by the validation pipeline behaviour when FluentValidation finds errors.
/// The API turns it into HTTP 400 with a <c>ValidationProblemDetails</c> body:
/// <c>{ "errors": { "Email": ["Email is required."] } }</c> (Handbook §12.5, §12.8).
/// </summary>
public sealed class ValidationException : Exception
{
    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.") => Errors = errors;

    /// <summary>Property name → list of messages.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

/// <summary>
/// Thrown when an optimistic concurrency check fails (someone else changed the row first).
/// Infrastructure converts EF Core's <c>DbUpdateConcurrencyException</c> into this so the
/// Application/API layers do not depend on EF Core. Mapped to HTTP 409 (Handbook §14.7).
/// </summary>
public sealed class ConcurrencyConflictException(string message, Exception? inner = null)
    : Exception(message, inner);
