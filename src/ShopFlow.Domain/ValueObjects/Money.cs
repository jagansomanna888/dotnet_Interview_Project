using ShopFlow.Domain.Exceptions;

namespace ShopFlow.Domain.ValueObjects;

/// <summary>
/// An amount of money in a currency.
/// </summary>
/// <remarks>
/// Concepts shown here:
/// <list type="bullet">
/// <item><b>readonly record struct</b> (C# 10) – a VALUE type: copied on assignment, compared by value,
/// small and cheap. Perfect for tiny values like money (Handbook §1.1, §2.1).</item>
/// <item><b>Value object</b> – no identity; ₹500 equals any other ₹500.</item>
/// <item><b>Operator overloading</b> – <c>price * quantity</c> reads like the business rule.</item>
/// <item><b>decimal</b> – always use decimal for money, never double (no rounding errors).</item>
/// </list>
/// </remarks>
public readonly record struct Money
{
    public const string DefaultCurrency = "INR";

    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (amount < 0)
            throw new BusinessRuleException("Money amount cannot be negative.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
            throw new BusinessRuleException("Currency must be a 3-letter ISO code, e.g. INR.");

        // Round to 2 decimals. AwayFromZero (2.345 -> 2.35) is what invoices expect; .NET defaults to banker's rounding.
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Currency = currency.ToUpperInvariant();
    }

    public static Money Zero(string currency = DefaultCurrency) => new(0, currency);

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        // Never go below zero, e.g. a discount bigger than the subtotal.
        return new Money(Math.Max(0, left.Amount - right.Amount), left.Currency);
    }

    public static Money operator *(Money money, int quantity) => new(money.Amount * quantity, money.Currency);

    public static Money operator *(Money money, decimal factor) => new(money.Amount * factor, money.Currency);

    private static void EnsureSameCurrency(Money a, Money b)
    {
        if (!string.Equals(a.Currency, b.Currency, StringComparison.Ordinal))
            throw new BusinessRuleException($"Cannot combine {a.Currency} with {b.Currency}.");
    }

    public override string ToString() => $"{Amount:0.00} {Currency}";
}
