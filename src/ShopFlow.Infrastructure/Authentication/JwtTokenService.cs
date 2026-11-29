using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Users;

namespace ShopFlow.Infrastructure.Authentication;

/// <summary>
/// Creates the short-lived JWT access token and the long-lived random refresh token (Handbook §13.2).
/// </summary>
/// <remarks>
/// <para><b>JWT</b> = three Base64Url parts <c>header.payload.signature</c>. The payload holds CLAIMS (user id, role, region …).
/// The signature (HMAC-SHA256 with our secret key) proves nobody changed the payload. The payload is only encoded,
/// NOT encrypted – never put secrets in it.</para>
/// <para><b>Access vs refresh token</b>: the access token is valid for minutes and sent with every request; if it leaks the damage
/// is limited. The refresh token is an opaque random string stored in the database, so it can be revoked on logout.</para>
/// <para>Lifetime: SINGLETON – no per-request state; options and the clock are singletons too (Handbook §11.3).</para>
/// </remarks>
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly SigningCredentials _signingCredentials;
    private readonly JsonWebTokenHandler _tokenHandler = new();   // thread-safe, reusable

    public JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;

        // Build the key once. SymmetricSecurityKey = the same secret signs AND verifies (HMAC).
        // Asymmetric RS256 (private key signs, public key verifies) is the choice when OTHER services must verify tokens.
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(_options.RefreshTokenDays);

    public AccessToken CreateAccessToken(User user)
    {
        var now = _timeProvider.GetUtcNow();
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        // Claim names come from ShopFlowClaims so the API's CurrentUser reads exactly the same strings.
        var claims = new List<Claim>
        {
            new(ShopFlowClaims.UserId, user.Id.ToString()),
            new(ShopFlowClaims.Email, user.Email.Value),
            new(ShopFlowClaims.FullName, user.FullName),
            new(ShopFlowClaims.Role, user.Role),
            new(ShopFlowClaims.Region, user.Region),
            // jti = unique token id; useful for logging or a future "deny list" of revoked tokens.
            new("jti", Guid.NewGuid().ToString())
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            // We pass UtcDateTime from TimeProvider (not DateTime.UtcNow) so tests can control the clock (Handbook §17.2).
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = _signingCredentials
        };

        // JsonWebTokenHandler is the modern, faster replacement of JwtSecurityTokenHandler (.NET 8+ uses it by default
        // inside JwtBearer). CreateToken returns the finished "xxx.yyy.zzz" string.
        var token = _tokenHandler.CreateToken(descriptor);

        return new AccessToken(token, expires);
    }

    public string GenerateRefreshToken()
    {
        // RandomNumberGenerator = CRYPTOGRAPHICALLY secure randomness. System.Random is predictable and must never be
        // used for tokens (Handbook §13.6). 64 bytes = 512 bits, impossible to guess.
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }
}
