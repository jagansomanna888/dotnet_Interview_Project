using System.Collections.Frozen;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Orders.Discounts;

namespace ShopFlow.Application.Discounts;

/// <summary>
/// Factory pattern (Handbook §3.3): turns the code a customer typed ("festive10") into a
/// <see cref="DiscountPolicy"/> strategy object (Handbook §3.4).
/// </summary>
/// <remarks>
/// <para>Open/Closed (Handbook §3.1 "O"): a new coupon = one more line in the table below plus (if it follows a new rule)
/// one new <see cref="DiscountPolicy"/> class. Nothing else changes.</para>
/// <para>The policies are stateless, so ONE instance of this factory is shared by all requests – registered as a
/// <b>singleton</b> (Handbook §3.2, §11.3).</para>
/// </remarks>
internal sealed class DiscountPolicyFactory : IDiscountPolicyFactory
{
    // FrozenDictionary (.NET 8): built once, read-only, optimised for the FASTEST lookups afterwards.
    // Perfect for a table that never changes at runtime (Handbook §4.1). Thread-safe because it is immutable.
    private static readonly FrozenDictionary<string, DiscountPolicy> Policies =
        new Dictionary<string, DiscountPolicy>
        {
            ["FESTIVE10"] = new PercentageDiscount("FESTIVE10", 10m),
            ["WELCOME5"] = new PercentageDiscount("WELCOME5", 5m),
            ["FLAT100"] = new FlatDiscount("FLAT100", amount: 100m, minimumSubtotal: 1000m)
        }
        // The comparer makes "festive10", "FESTIVE10" and "Festive10" the same key.
        .ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public DiscountPolicy? Resolve(string? code)
    {
        // Null Object pattern: "no code" is a valid answer and returns a real object, not null (Handbook §3.7).
        if (string.IsNullOrWhiteSpace(code))
            return NoDiscount.Instance;

        // TryGetValue = one hash lookup; null means "unknown code" and the handler turns it into a validation error.
        return Policies.TryGetValue(code.Trim(), out var policy) ? policy : null;
    }
}
