using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.ExternalApis;

/// <summary>
/// Typed HTTP client for the public Frankfurter exchange-rate API (Handbook §16.2, §20.7 "unreliable 3rd party").
/// </summary>
/// <remarks>
/// <para><b>Why a typed client from <c>AddHttpClient</c>, and never <c>new HttpClient()</c> per call?</b>
/// Every <c>new HttpClient()</c> opens its own sockets; under load they stay in TIME_WAIT and the server runs out of ports
/// (socket exhaustion). A single static HttpClient fixes that but never notices DNS changes.
/// <c>IHttpClientFactory</c> pools and recycles the underlying handlers (Handbook §7.5).</para>
/// <para><b>Resilience:</b> <c>AddStandardResilienceHandler()</c> (see DependencyInjection) adds, in order: rate limiter,
/// total timeout, RETRY with backoff for transient errors, CIRCUIT BREAKER (stop calling a service that keeps failing),
/// and a per-attempt timeout. This class only handles what is left after all that: it returns <c>null</c>, which means
/// "rate unknown", and the caller decides what to do (graceful degradation).</para>
/// <para>The typed client is registered TRANSIENT by <c>AddHttpClient&lt;,&gt;</c> (Handbook §11.3).</para>
/// </remarks>
public sealed class ExchangeRateClient(HttpClient httpClient, ILogger<ExchangeRateClient> logger) : IExchangeRateClient
{
    public async Task<decimal?> GetRateAsync(string fromCurrency, string toCurrency, CancellationToken cancellationToken = default)
    {
        var from = fromCurrency.Trim().ToUpperInvariant();
        var to = toCurrency.Trim().ToUpperInvariant();

        if (from == to) return 1m;   // no network call needed

        try
        {
            // Relative URL + BaseAddress from configuration. EscapeDataString protects the URL from odd characters.
            var url = $"latest?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}";

            // GetFromJsonAsync: send GET, check the status code (throws HttpRequestException on 4xx/5xx),
            // and deserialize the JSON body with System.Text.Json (web defaults: case-insensitive names).
            var response = await httpClient.GetFromJsonAsync<RatesResponse>(url, cancellationToken);

            return response?.Rates is { } rates && rates.TryGetValue(to, out var rate) ? rate : null;
        }
        // EXCEPTION FILTER (Handbook §8.4): "when (...)" decides whether this catch handles the exception, BEFORE the stack unwinds.
        // Key point: a TaskCanceledException can mean (a) the CALLER cancelled – we must let it propagate, or
        // (b) the HttpClient TIMED OUT – we handle it. Checking the caller's token tells them apart.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                                   ex is HttpRequestException or TaskCanceledException or TimeoutException
                                       or BrokenCircuitException or System.Text.Json.JsonException)
        {
            // TimeoutException covers Polly's TimeoutRejectedException; BrokenCircuitException = circuit is open.
            logger.LogWarning(ex, "Exchange rate lookup {From}->{To} failed; returning null", from, to);
            return null;
        }
    }

    // Shape of {"amount":1.0,"base":"USD","date":"2025-01-02","rates":{"INR":83.1}}. We only need "rates".
    // A private nested record = a tiny DTO that nobody else needs to see (Handbook §2.1, §2.7).
    private sealed record RatesResponse(Dictionary<string, decimal>? Rates);
}
