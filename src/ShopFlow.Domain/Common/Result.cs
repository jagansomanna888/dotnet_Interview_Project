namespace ShopFlow.Domain.Common;

/// <summary>What kind of failure happened. The API maps each to an HTTP status code.</summary>
public enum ErrorType
{
    Failure = 0,      // 500 / generic
    Validation = 1,   // 400
    NotFound = 2,     // 404
    Conflict = 3,     // 409 (duplicate, concurrency)
    Forbidden = 4,    // 403
    Unauthorized = 5, // 401
    BusinessRule = 6  // 422 Unprocessable Entity
}

/// <summary>
/// A failure description. <c>sealed record</c> = immutable data with value equality (Handbook §2.1).
/// </summary>
/// <param name="Code">Machine-readable code, e.g. "Order.NotFound".</param>
/// <param name="Message">Human-readable message.</param>
/// <param name="Type">Category used to choose the HTTP status code.</param>
public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    // Static factory methods make call sites short and readable.
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);
    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);
}

/// <summary>
/// The <b>Result pattern</b> (Handbook §8.5): return expected business failures as values
/// instead of throwing exceptions. Exceptions are for truly unexpected problems.
/// </summary>
/// <remarks>
/// Why? Exceptions are slow and invisible in method signatures.
/// <c>Task&lt;Result&lt;OrderDto&gt;&gt;</c> tells every caller "this can fail – handle it".
/// </remarks>
public class Result
{
    protected Result(bool isSuccess, Error error)
    {
        // Guard: a success cannot carry an error, a failure must carry one.
        if (isSuccess && error != Error.None || !isSuccess && error == Error.None)
            throw new ArgumentException("Invalid result state.", nameof(error));

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);
    public static Result<T> Success<T>(T value) => new(value, true, Error.None);
    public static Result<T> Failure<T>(Error error) => new(default, false, error);

    // Lets a command handler write "return Error.NotFound(...);" when it returns a plain Result.
    public static implicit operator Result(Error error) => Failure(error);
}

/// <summary>A result that carries a value when it succeeds. Generic class (Handbook §4.3).</summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T? value, bool isSuccess, Error error) : base(isSuccess, error) => _value = value;

    /// <summary>The value. Reading it on a failed result is a programming bug, so we throw.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot read the value of a failed result.");

    // Implicit conversions let a handler simply "return dto;" or "return error;".
    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure<T>(error);
}
