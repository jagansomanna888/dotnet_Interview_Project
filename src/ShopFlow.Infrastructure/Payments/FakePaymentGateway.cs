using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Payments;

/// <summary>
/// Payment provider "fakepay": ALWAYS succeeds. Used for demos and tests (Strategy pattern, Handbook §3.4).
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public const string ProviderName = "fakepay";

    public string Name => ProviderName;

    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        // Reference like "FP-3F9A1C2B". A real provider returns its own transaction id.
        // The IdempotencyKey in the request is what a real gateway uses to refuse double charges (Handbook §20.4).
        var reference = $"FP-{Guid.NewGuid():N}"[..11].ToUpperInvariant();
        return Task.FromResult(PaymentResult.Success(reference));
    }
}
