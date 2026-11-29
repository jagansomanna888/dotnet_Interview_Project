using ShopFlow.Application.Discounts;
using ShopFlow.Domain.Orders.Discounts;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Concept: <b>testing a pure function / factory</b>. No mocks are needed because the factory has no dependencies (Handbook §3.3).
/// </summary>
public class DiscountPolicyFactoryTests
{
    private readonly DiscountPolicyFactory _factory = new();

    [Theory]
    [InlineData("FESTIVE10")]
    [InlineData("festive10")]       // case-insensitive
    [InlineData("  Festive10  ")]   // surrounding spaces are trimmed
    public void Resolve_KnownCodeInAnyCase_ReturnsMatchingPolicy(string input)
    {
        // Act
        var policy = _factory.Resolve(input);

        // Assert
        Assert.NotNull(policy);
        Assert.Equal("FESTIVE10", policy!.Code);
    }

    [Theory]
    [InlineData("FESTIVE10", "2000", "200.00")]   // 10 %
    [InlineData("WELCOME5", "2000", "100.00")]    // 5 %
    [InlineData("FLAT100", "1000", "100.00")]     // flat 100 at the minimum subtotal
    [InlineData("FLAT100", "999", "0.00")]        // below the minimum → no discount
    public void Resolve_KnownCode_CalculatesExpectedDiscount(string code, string subtotal, string expectedDiscount)
    {
        // Arrange – decimals are passed as strings because decimal literals cannot be used in attributes.
        var policy = _factory.Resolve(code)!;
        var money = new Money(decimal.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture), "INR");

        // Act
        var discount = policy.Calculate(money);

        // Assert
        Assert.Equal(decimal.Parse(expectedDiscount, System.Globalization.CultureInfo.InvariantCulture), discount.Amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_NoCodeEntered_ReturnsNoDiscountNullObject(string? input)
    {
        // Act
        var policy = _factory.Resolve(input);

        // Assert – "no code" is valid and returns the shared NoDiscount object (Null Object pattern).
        Assert.Same(NoDiscount.Instance, policy);
    }

    [Theory]
    [InlineData("BOGUS")]
    [InlineData("FESTIVE11")]
    public void Resolve_UnknownCode_ReturnsNull(string input)
    {
        Assert.Null(_factory.Resolve(input));
    }
}
