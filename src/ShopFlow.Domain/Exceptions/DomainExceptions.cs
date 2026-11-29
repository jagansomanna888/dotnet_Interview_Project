namespace ShopFlow.Domain.Exceptions;

/// <summary>
/// Base class for all exceptions thrown by our own code. Custom exceptions inherit from
/// <see cref="Exception"/> (Handbook §8.3). The global exception handler in the API turns
/// each one into the right HTTP status code + ProblemDetails JSON (Handbook §12.8).
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
    protected DomainException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Thrown when an entity method is called in a way that breaks a business rule,
/// e.g. shipping an order that is not paid yet. Mapped to HTTP 422.
/// </summary>
/// <remarks>Primary constructor on a class, C# 12 (Handbook §9.5).</remarks>
public sealed class BusinessRuleException(string message) : DomainException(message);

/// <summary>
/// Thrown when something that must exist does not. Mapped to HTTP 404.
/// Usage: <c>var order = await repo.GetAsync(id) ?? throw new NotFoundException(nameof(Order), id);</c>
/// </summary>
public sealed class NotFoundException(string entityName, object key)
    : DomainException($"{entityName} with id '{key}' was not found.")
{
    public string EntityName { get; } = entityName;
    public object Key { get; } = key;
}
