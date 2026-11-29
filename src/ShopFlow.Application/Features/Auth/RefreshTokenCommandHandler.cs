using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Swaps a valid refresh token for a new access token AND a new refresh token
/// (<b>refresh token rotation</b>, Handbook §13.2).
/// </summary>
/// <remarks>
/// Rotation: each refresh token can be used only ONCE. If an attacker steals an old token, it is already revoked
/// and useless once the real user has refreshed.
/// </remarks>
internal sealed class RefreshTokenCommandHandler(
    IUserRepository users,
    IJwtTokenService jwtTokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RefreshTokenCommand, AuthResponse>
{
    private static readonly Error InvalidToken =
        Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid or expired.");

    public async Task<Result<AuthResponse>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        var stored = await users.GetRefreshTokenAsync(command.RefreshToken, cancellationToken);

        // Unknown, revoked and expired tokens all give the same answer.
        if (stored is null || !stored.IsActive(now))
            return InvalidToken;

        var user = await users.GetByIdAsync(stored.UserId, cancellationToken);
        if (user is null)
            return InvalidToken;

        stored.Revoke(now);   // old token dies...
        var response = AuthResponseFactory.Issue(user, jwtTokenService, users, timeProvider);   // ...new one is born

        // Revoke + insert are saved together or not at all (Handbook §14.6).
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}
