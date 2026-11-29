using ShopFlow.Domain.Common;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.UnitTests;

/// <summary>
/// Concept: <b>the Result pattern</b> (Handbook §8.5). Invalid user input is EXPECTED, so <see cref="Email.Create"/>
/// returns a failed <see cref="Result{T}"/> instead of throwing. A [Theory] checks many inputs with one test body.
/// </summary>
public class EmailTests
{
    [Theory]
    [InlineData("john@example.com", "john@example.com")]
    [InlineData("  John.Doe@Example.COM  ", "john.doe@example.com")]   // trimmed + lower-cased
    [InlineData("a@b.co", "a@b.co")]
    public void Create_ValidInput_ReturnsNormalisedEmail(string input, string expected)
    {
        // Act
        var result = Email.Create(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Value);
    }

    [Theory]
    [InlineData("plainaddress")]      // no @
    [InlineData("@example.com")]      // nothing before @
    [InlineData("a@@b.com")]          // two @
    [InlineData("a@b")]               // no dot in the domain
    [InlineData("   ")]               // only spaces
    public void Create_InvalidInput_ReturnsValidationFailure(string input)
    {
        // Act
        var result = Email.Create(input);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Email.Invalid", result.Error.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Create_NullOrEmpty_ReturnsEmptyError(string? input)
    {
        var result = Email.Create(input);

        Assert.True(result.IsFailure);
        Assert.Equal("Email.Empty", result.Error.Code);
    }

    [Fact]
    public void Equality_SameAddressDifferentCase_AreEqual()
    {
        // Arrange – both are normalised to lower case, and a record compares by value.
        var a = Email.Create("USER@example.com").Value;
        var b = Email.Create("user@EXAMPLE.com").Value;

        // Assert
        Assert.Equal(a, b);
    }
}
