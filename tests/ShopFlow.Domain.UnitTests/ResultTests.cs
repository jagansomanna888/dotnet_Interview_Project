using ShopFlow.Domain.Common;

namespace ShopFlow.Domain.UnitTests;

/// <summary>
/// Concept: the <b>Result pattern</b> with implicit conversions (Handbook §8.5). Handlers can simply
/// <c>return value;</c> or <c>return error;</c>, and callers must check <c>IsSuccess</c> before reading the value.
/// </summary>
public class ResultTests
{
    [Fact]
    public void ImplicitConversion_FromValue_CreatesSuccessResult()
    {
        // Act – no "Result.Success(...)" call: the implicit operator does it.
        Result<int> result = 42;

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(42, result.Value);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void ImplicitConversion_FromError_CreatesFailureResult()
    {
        // Arrange
        var error = Error.NotFound("Order.NotFound", "Order was not found.");

        // Act
        Result<string> result = error;

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);   // Error is a record → value equality
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public void Value_OnFailedResult_ThrowsInvalidOperationException()
    {
        // Arrange
        Result<int> result = Error.Validation("X.Invalid", "Invalid.");

        // Act + Assert – reading Value of a failure is a programming bug, so it throws.
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Failure_WithErrorNone_ThrowsArgumentException()
    {
        // A failure without a reason would be useless, so the constructor guard rejects it.
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void Success_NonGeneric_HasNoError()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.Equal(Error.None, result.Error);
    }

    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Forbidden)]
    [InlineData(ErrorType.Unauthorized)]
    [InlineData(ErrorType.BusinessRule)]
    public void ErrorFactories_SetTheMatchingErrorType(ErrorType expected)
    {
        // Act
        var error = expected switch
        {
            ErrorType.Validation => Error.Validation("c", "m"),
            ErrorType.NotFound => Error.NotFound("c", "m"),
            ErrorType.Conflict => Error.Conflict("c", "m"),
            ErrorType.Forbidden => Error.Forbidden("c", "m"),
            ErrorType.Unauthorized => Error.Unauthorized("c", "m"),
            _ => Error.BusinessRule("c", "m")
        };

        // Assert
        Assert.Equal(expected, error.Type);
    }
}
