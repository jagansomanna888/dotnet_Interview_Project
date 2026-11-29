using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Features.Auth;

/// <summary>Checks email + password and returns tokens.</summary>
internal sealed class LoginCommandHandler(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<LoginCommand, AuthResponse>
{
    // One shared error object (immutable record) used for EVERY kind of login failure.
    // Why: if we said "no such user" for one case and "wrong password" for another, an attacker could test
    // thousands of emails and learn which ones have accounts = USER ENUMERATION (Handbook §13.5).
    // Same message + same status code (401) for both cases removes that leak.
    private static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Invalid email or password.");

    public async Task<Result<AuthResponse>> HandleAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        // A malformed email gets the SAME generic error – it must not reveal anything either.
        var emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
            return InvalidCredentials;

        var user = await users.GetByEmailAsync(emailResult.Value, cancellationToken);

        // Unknown user and wrong password → identical answer. (Production hardening: also hash a dummy password
        // for unknown users so response TIME does not reveal the difference – a "timing attack", Handbook §13.5.)
        if (user is null || !passwordHasher.Verify(user.PasswordHash, command.Password))
            return InvalidCredentials;

        var response = AuthResponseFactory.Issue(user, jwtTokenService, users, timeProvider);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}
