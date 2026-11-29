using ShopFlow.Domain.Orders.Discounts;
using ShopFlow.Domain.Users;

namespace ShopFlow.Application.Abstractions.Services;

// =====================================================================================
//  Ports to the outside world. Application defines WHAT it needs; Infrastructure or Api
//  decides HOW (Dependency Inversion, Handbook §3.1 "D").
//  Small focused interfaces = Interface Segregation (Handbook §3.1 "I").
// =====================================================================================

/// <summary>Who is calling? Implemented in the Api layer from <c>HttpContext.User</c> (JWT claims).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    string? Email { get; }
    string? Role { get; }
    string? Region { get; }
    bool IsInRole(string role);
}

/// <summary>Salted password hashing (PBKDF2 via ASP.NET Core Identity). Never store plain passwords (Handbook §13.6).</summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hashedPassword, string providedPassword);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAtUtc);

/// <summary>Creates JWT access tokens and random refresh tokens (Handbook §13.2).</summary>
public interface IJwtTokenService
{
    AccessToken CreateAccessToken(User user);
    string GenerateRefreshToken();
    TimeSpan RefreshTokenLifetime { get; }
}

/// <summary>
/// Cache abstraction. Implemented with .NET 9+ <c>HybridCache</c>: in-memory first, then Redis,
/// with stampede protection (Handbook §16.1).
/// </summary>
public interface ICacheService
{
    /// <summary>Cache-aside: return the cached value, or run <paramref name="factory"/> once and cache it.</summary>
    ValueTask<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, ValueTask<T>> factory,
        TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default);
}

public sealed record EmailMessage(string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed record PaymentRequest(Guid OrderId, string OrderNumber, decimal Amount, string Currency, string IdempotencyKey);

public sealed record PaymentResult(bool Succeeded, string? Reference, string? FailureReason)
{
    public static PaymentResult Success(string reference) => new(true, reference, null);
    public static PaymentResult Failed(string reason) => new(false, null, reason);
}

/// <summary>One payment provider. Several implementations are registered as KEYED services (Handbook §3.4).</summary>
public interface IPaymentGateway
{
    string Name { get; }
    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Picks a gateway by name at runtime – Factory + Strategy patterns (Handbook §3.3, §3.4).</summary>
public interface IPaymentGatewayFactory
{
    IReadOnlyCollection<string> SupportedProviders { get; }

    /// <summary>Returns null when the provider name is unknown.</summary>
    IPaymentGateway? Get(string provider);
}

/// <summary>Pushes live order updates to browsers. Implemented with SignalR in the Api (React handbook §9.4).</summary>
public interface IOrderNotifier
{
    Task OrderStatusChangedAsync(Guid orderId, Guid customerId, string orderNumber, string status,
        CancellationToken cancellationToken = default);
}

/// <summary>Typed HttpClient to an external FX-rate API, protected by retries + circuit breaker (Handbook §16.2).</summary>
public interface IExchangeRateClient
{
    /// <summary>Returns null when the external service is unavailable.</summary>
    Task<decimal?> GetRateAsync(string fromCurrency, string toCurrency, CancellationToken cancellationToken = default);
}

/// <summary>Turns a discount code typed by the customer into a <see cref="DiscountPolicy"/> (Factory pattern).</summary>
public interface IDiscountPolicyFactory
{
    /// <summary>Returns <see cref="NoDiscount"/> for null/empty codes; null for unknown codes.</summary>
    DiscountPolicy? Resolve(string? code);
}
