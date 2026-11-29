using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.Orders.Discounts;

/// <summary>
/// <b>Strategy pattern + polymorphism + Open/Closed principle</b> (Handbook §2.2, §3.1 "O", §3.4).
/// </summary>
/// <remarks>
/// Each discount rule is its own class. To add a new discount you ADD a class –
/// you never edit a growing <c>switch</c> inside <c>Order</c>.
/// <c>Order.ApplyDiscount(policy)</c> just calls <c>policy.Calculate(subtotal)</c>;
/// which code runs depends on the real object type at runtime (polymorphism / overriding, §2.4).
/// </remarks>
public abstract class DiscountPolicy
{
    /// <summary>Code the customer types at checkout, e.g. "FESTIVE10".</summary>
    public abstract string Code { get; }

    /// <summary>Returns the discount AMOUNT (not the new total) for the given subtotal.</summary>
    public abstract Money Calculate(Money subtotal);
}

/// <summary>No discount. Using an object instead of <c>null</c> = "Null Object pattern".</summary>
public sealed class NoDiscount : DiscountPolicy
{
    public static readonly NoDiscount Instance = new();
    public override string Code => "NONE";
    public override Money Calculate(Money subtotal) => Money.Zero(subtotal.Currency);
}

/// <summary>A percentage off, e.g. 10% during a festival sale.</summary>
public sealed class PercentageDiscount : DiscountPolicy
{
    private readonly decimal _percent;

    public PercentageDiscount(string code, decimal percent)
    {
        // Throw helpers added in .NET 8 keep guard clauses one line long.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 50m);
        Code = code;
        _percent = percent;
    }

    public override string Code { get; }
    public override Money Calculate(Money subtotal) => subtotal * (_percent / 100m);
}

/// <summary>A flat amount off when the subtotal is above a minimum, e.g. ₹100 off above ₹1,000.</summary>
public sealed class FlatDiscount(string code, decimal amount, decimal minimumSubtotal) : DiscountPolicy
{
    public override string Code { get; } = code;

    public override Money Calculate(Money subtotal) =>
        subtotal.Amount >= minimumSubtotal
            ? new Money(Math.Min(amount, subtotal.Amount), subtotal.Currency)
            : Money.Zero(subtotal.Currency);
}
