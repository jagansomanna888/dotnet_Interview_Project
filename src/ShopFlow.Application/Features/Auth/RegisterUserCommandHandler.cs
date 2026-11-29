using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Creates a new Customer account and logs the user in straight away.
/// </summary>
/// <remarks>
/// Primary constructor (C# 12): the parameters are captured and usable in every method (Handbook §9.5).
/// <c>internal sealed</c>: only the mediator needs this class; the unit-test project sees it via InternalsVisibleTo (Handbook §2.7).
/// </remarks>
internal sealed class RegisterUserCommandHandler(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<RegisterUserCommand, AuthResponse>
{
    public async Task<Result<AuthResponse>> HandleAsync(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        // The Email value object validates and normalises (lower-case). Invalid input = expected → Result, not exception (Handbook §8.5).
        var emailResult = Email.Create(command.Email);
        if (emailResult.IsFailure)
            return emailResult.Error;   // implicit conversion Error → Result<AuthResponse>

        var email = emailResult.Value;

        // Friendly duplicate check. A UNIQUE index in the database is still the real guard against two
        // simultaneous registrations (this check alone has a race window, Handbook §20.3).
        if (await users.EmailExistsAsync(email, cancellationToken))
            return Error.Conflict("User.EmailTaken", "An account with this email already exists.");

        // Only the HASH is stored (Handbook §13.6). Self-registration ALWAYS gets the Customer role,
        // the role is never taken from the request (mass assignment, Handbook §13.5).
        var user = User.Create(email, command.FullName, passwordHasher.Hash(command.Password), Roles.Customer, command.Region);
        users.Add(user);

        var response = AuthResponseFactory.Issue(user, jwtTokenService, users, timeProvider);

        // ONE SaveChanges: the user and the refresh token are saved in one transaction.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }
}
