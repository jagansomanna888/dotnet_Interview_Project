using System.Globalization;
using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.UnitTests;

/// <summary>
/// Concept: <b>testing a value object</b>. <see cref="Money"/> is a <c>readonly record struct</c>: it is compared by value,
/// never changes after creation, and rejects invalid states in its constructor (Handbook §1.1, §2.1).
/// </summary>
public class MoneyTests
{
    [Fact]
    public void Add_SameCurrency_ReturnsSum()
    {
        // Arrange
        var a = new Money(100.50m, "INR");
        var b = new Money(49.50m, "INR");

        // Act
        var sum = a + b;

        // Assert – Money is a record struct, so == compares Amount AND Currency.
        Assert.Equal(new Money(150m, "INR"), sum);
    }

    [Fact]
    public void Subtract_ResultWouldBeNegative_ClampsToZero()
    {
        // Act – "a discount bigger than the subtotal" must not create negative money.
        var result = new Money(50m, "INR") - new Money(80m, "INR");

        // Assert
        Assert.Equal(Money.Zero("INR"), result);
    }

    [Fact]
    public void Multiply_ByQuantity_ReturnsLineTotal()
    {
        // Act
        var total = new Money(199.99m, "INR") * 3;

        // Assert
        Assert.Equal(599.97m, total.Amount);
    }

    [Fact]
    public void Multiply_ByDecimalFactor_RoundsToTwoDecimals()
    {
        // Act – 10 % of 333.33 is 33.333, stored as 33.33.
        var tenPercent = new Money(333.33m, "INR") * 0.10m;

        // Assert
        Assert.Equal(33.33m, tenPercent.Amount);
    }

    [Fact]
    public void Constructor_NegativeAmount_ThrowsBusinessRuleException()
    {
        Assert.Throws<BusinessRuleException>(() => new Money(-0.01m, "INR"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("RS")]       // too short
    [InlineData("RUPEE")]    // too long
    public void Constructor_InvalidCurrencyCode_ThrowsBusinessRuleException(string currency)
    {
        Assert.Throws<BusinessRuleException>(() => new Money(1m, currency));
    }

    [Fact]
    public void Add_DifferentCurrencies_ThrowsBusinessRuleException()
    {
        // Arrange
        var rupees = new Money(100m, "INR");
        var dollars = new Money(1m, "USD");

        // Act + Assert – you cannot add rupees to dollars without an exchange rate.
        Assert.Throws<BusinessRuleException>(() => rupees + dollars);
        Assert.Throws<BusinessRuleException>(() => rupees - dollars);
    }

    // Rounding rule: MidpointRounding.AwayFromZero – 2.345 becomes 2.35 (invoice style).
    // .NET's default is banker's rounding (to even), which would give 2.34. This test documents that decision (Handbook §1.4).
    // Decimal literals cannot be used in attributes, so the numbers are passed as strings and parsed.
    [Theory]
    [InlineData("2.345", "2.35")]
    [InlineData("2.344", "2.34")]
    [InlineData("2.355", "2.36")]
    [InlineData("0.005", "0.01")]
    [InlineData("10", "10.00")]
    public void Constructor_AmountWithManyDecimals_RoundsAwayFromZero(string input, string expected)
    {
        // Arrange
        var amount = decimal.Parse(input, CultureInfo.InvariantCulture);

        // Act
        var money = new Money(amount, "INR");

        // Assert
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), money.Amount);
    }

    [Fact]
    public void Equality_SameAmountAndCurrencyDifferentCase_AreEqual()
    {
        // Arrange – the constructor normalises "inr" to "INR".
        var a = new Money(500m, "INR");
        var b = new Money(500m, "inr");

        // Assert – value semantics: no identity, only values (Handbook §2.1).
        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
