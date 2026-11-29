using Microsoft.Extensions.DependencyInjection;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Payments;

/// <summary>
/// Chooses the payment gateway by name at runtime (Factory + Strategy patterns, Handbook §3.3, §3.4).
/// </summary>
/// <remarks>
/// <para><b>Keyed services</b> (.NET 8+, Handbook §3.4, §11.3): several classes implement the same interface and are registered
/// with a KEY: <c>AddKeyedScoped&lt;IPaymentGateway, FakePaymentGateway&gt;("fakepay")</c>.
/// Resolving by key gives the right implementation without an <c>if/switch</c> and without a hand-made dictionary:
/// <c>serviceProvider.GetKeyedService&lt;IPaymentGateway&gt;("simcard")</c>.
/// Adding a provider = write a class + one registration line; this factory does not change (Open/Closed).</para>
/// <para>Lifetime: SCOPED, because the gateways are scoped and a singleton factory would capture the root provider
/// and keep the gateways alive forever (captive dependency, Handbook §11.3, §7.5).</para>
/// </remarks>
public sealed class PaymentGatewayFactory(IServiceProvider serviceProvider) : IPaymentGatewayFactory
{
    // Collection expression (Handbook §9.6). Must match the keys used in DependencyInjection.
    public IReadOnlyCollection<string> SupportedProviders { get; } = [FakePaymentGateway.ProviderName, SimulatedCardGateway.ProviderName];

    public IPaymentGateway? Get(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider)) return null;

        // GetKeyedService returns null for an unknown key (GetRequiredKeyedService would throw).
        // Keys are compared with Equals, so we normalise the user's text to lower case first.
        return serviceProvider.GetKeyedService<IPaymentGateway>(provider.Trim().ToLowerInvariant());
    }
}
