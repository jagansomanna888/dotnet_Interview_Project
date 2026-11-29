using ShopFlow.Application.Abstractions.Messaging;

namespace ShopFlow.Application.Features.Auth;

// Commands and queries for authentication. Each is a small immutable record (Handbook §9.3).
// The matching handler lives in its own file in this folder (one class per use case).

/// <summary>Self-registration. New users always get the Customer role.</summary>
public sealed record RegisterUserCommand(string Email, string FullName, string Password, string Region) : ICommand<AuthResponse>;

public sealed record LoginCommand(string Email, string Password) : ICommand<AuthResponse>;

/// <summary>Swap a valid refresh token for a new access token (and rotate the refresh token).</summary>
public sealed record RefreshTokenCommand(string RefreshToken) : ICommand<AuthResponse>;

/// <summary>Revokes the refresh token. The short-lived access token simply expires (Handbook §13.2).</summary>
public sealed record LogoutCommand(string RefreshToken) : ICommand;

public sealed record GetCurrentUserQuery : IQuery<UserDto>;
