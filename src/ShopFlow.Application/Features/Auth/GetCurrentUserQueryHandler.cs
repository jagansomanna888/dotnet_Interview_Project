using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Auth;

/// <summary>Returns the profile of the caller identified by the JWT.</summary>
internal sealed class GetCurrentUserQueryHandler(ICurrentUser currentUser, IUserRepository users)
    : IQueryHandler<GetCurrentUserQuery, UserDto>
{
    public async Task<Result<UserDto>> HandleAsync(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        // The id comes from the signed token, never from the request: nobody can ask for another user's profile (Handbook §13.5).
        if (currentUser.UserId is not { } userId)
            return Error.Unauthorized("Auth.NotAuthenticated", "You must be logged in.");

        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Error.NotFound("User.NotFound", "The user no longer exists.");

        return AuthResponseFactory.ToDto(user);
    }
}
