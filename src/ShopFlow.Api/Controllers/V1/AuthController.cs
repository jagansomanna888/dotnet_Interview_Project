using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Extensions;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Auth;

namespace ShopFlow.Api.Controllers.V1;

/// <summary>
/// Register, log in, refresh and log out. Returns a short-lived JWT access token plus a long-lived refresh token (Handbook §13.2).
/// </summary>
/// <remarks>
/// The command records are used directly as request bodies: they are small DTOs.
/// MASS-ASSIGNMENT SAFETY (Handbook §13.5): <see cref="RegisterUserCommand"/> has no <c>Role</c> property, so a
/// client cannot send <c>"role": "Admin"</c>. The handler always creates a Customer.
/// Every action carries its own [AllowAnonymous] / [Authorize] because [AllowAnonymous] on the class would
/// override an [Authorize] on an action.
/// </remarks>
[ApiController]                                   // automatic 400 for invalid models, body/query binding inference (Handbook §12.2)
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")] // -> api/v1/auth
[EnableRateLimiting(ServiceCollectionExtensions.AuthRateLimitPolicy)] // 10 requests/minute per IP (brute-force protection)
[Produces("application/json")]
public sealed class AuthController(ISender sender) : ControllerBase
{
    /// <summary>Creates a new Customer account and signs it in.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.SendAsync(command, cancellationToken);
        return result.ToActionResult(this, response => StatusCode(StatusCodes.Status201Created, response));
    }

    /// <summary>Exchanges email + password for tokens.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Login(LoginCommand command, CancellationToken cancellationToken) =>
        (await sender.SendAsync(command, cancellationToken)).ToActionResult(this);

    /// <summary>Swaps a valid refresh token for a new access token and rotates the refresh token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous] // the access token has expired, so the caller cannot be authenticated yet
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshTokenCommand command, CancellationToken cancellationToken) =>
        (await sender.SendAsync(command, cancellationToken)).ToActionResult(this);

    /// <summary>Revokes the refresh token. The access token simply expires on its own (Handbook §13.2).</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Logout(LogoutCommand command, CancellationToken cancellationToken) =>
        (await sender.SendAsync(command, cancellationToken)).ToActionResult(this);

    /// <summary>Returns the profile of the signed-in user (taken from the JWT, not from the request).</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken cancellationToken) =>
        (await sender.SendAsync(new GetCurrentUserQuery(), cancellationToken)).ToActionResult(this);
}
