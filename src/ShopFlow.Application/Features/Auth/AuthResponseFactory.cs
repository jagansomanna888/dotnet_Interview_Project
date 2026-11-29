using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Users;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Shared helper used by Register, Login and Refresh so the "issue tokens" steps are written once (DRY).
/// A static helper class is enough here: it has no state and no dependencies of its own (Handbook §2.6).
/// </summary>
internal static class AuthResponseFactory
{
    /// <summary>
    /// Creates an access token (JWT) AND a refresh token, stages the refresh token for saving and builds the response.
    /// The caller must still call <c>SaveChangesAsync</c> (Unit of Work, Handbook §3.5).
    /// </summary>
    public static AuthResponse Issue(User user, IJwtTokenService jwtTokenService, IUserRepository users, TimeProvider timeProvider)
    {
        // Short-lived access token: sent with every API call (Handbook §13.2).
        var accessToken = jwtTokenService.CreateAccessToken(user);

        // Long-lived refresh token: random string stored in the DB so it can be revoked on logout (Handbook §13.2).
        var refreshTokenValue = jwtTokenService.GenerateRefreshToken();
        var expiresAt = timeProvider.GetUtcNow().Add(jwtTokenService.RefreshTokenLifetime);   // never DateTime.Now (Handbook §17.2)
        users.AddRefreshToken(RefreshToken.Issue(user.Id, refreshTokenValue, expiresAt));

        return new AuthResponse(accessToken.Token, accessToken.ExpiresAtUtc, refreshTokenValue, ToDto(user));
    }

    /// <summary>Entity → DTO. We copy only safe fields: never the password hash (Handbook §13.5 data exposure).</summary>
    public static UserDto ToDto(User user) =>
        new(user.Id, user.Email.Value, user.FullName, user.Role, user.Region);
}
