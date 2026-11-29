using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Payments;

/// <summary>
/// Payment provider "simcard": simulates a card network (Strategy pattern, Handbook §3.4).
/// It is slow (network latency) and can decline: amounts above 100,000 or currencies other than INR/USD.
/// </summary>
public sealed class SimulatedCardGateway : IPaymentGateway
{
    public const string ProviderName = "simcard";
    private const decimal MaxAmount = 100_000m;

    public string Name => ProviderName;

    public async Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        // Task.Delay is the ASYNC way to wait: the thread goes back to the pool while we "wait for the bank".
        // Thread.Sleep would block a thread for the whole time (Handbook §6.1, §6.3).
        // Passing the token lets a cancelled HTTP request stop the wait immediately (Handbook §6.8).
        await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken);

        // Business declines are EXPECTED outcomes → returned as a failed result, not thrown (Handbook §8.5).
        if (request.Amount > MaxAmount)
            return PaymentResult.Failed($"Card declined: amount exceeds the limit of {MaxAmount:N0}.");

        if (request.Currency is not ("INR" or "USD"))   // pattern matching with "not" + "or" (Handbook §9.2)
            return PaymentResult.Failed($"Card declined: currency {request.Currency} is not supported.");

        return PaymentResult.Success($"SC-{Guid.NewGuid():N}"[..11].ToUpperInvariant());
    }
}
