using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Logout = revoke the refresh token. The access token (JWT) cannot be cancelled; it just expires after a few minutes
/// (Handbook §13.2 "How do you log out with JWT?").
/// </summary>
internal sealed class LogoutCommandHandler(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<LogoutCommand>
{
    public async Task<Result> HandleAsync(LogoutCommand command, CancellationToken cancellationToken)
    {
        var token = await users.GetRefreshTokenAsync(command.RefreshToken, cancellationToken);

        if (token is not null)
        {
            token.Revoke(timeProvider.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // Success either way: logout is idempotent (calling it twice is harmless, Handbook §12.1)
        // and we do not tell the caller whether the token existed.
        return Result.Success();
    }
}
