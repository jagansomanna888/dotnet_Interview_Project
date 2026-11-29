using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Api.Services;

/// <summary>
/// Implements the Application port <see cref="ICurrentUser"/> by reading the JWT claims of the current request.
/// Application handlers depend on the interface only, so they never see <c>HttpContext</c> (Clean Architecture, Handbook §18.1).
/// </summary>
/// <remarks>
/// Registered as SCOPED. <see cref="IHttpContextAccessor"/> is a singleton that uses AsyncLocal to find the
/// request of the current async flow, so a scoped consumer gets the correct user (Handbook §11.3).
/// </remarks>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    // HttpContext can be null outside a request (e.g. a background job), so everything below is null-safe (Handbook §9.1).
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    // Guid.TryParse: a malformed "sub" claim yields null instead of an exception.
    public Guid? UserId => Guid.TryParse(Principal?.FindFirst(ShopFlowClaims.UserId)?.Value, out var id) ? id : null;

    public string? Email => Principal?.FindFirst(ShopFlowClaims.Email)?.Value;

    public string? Role => Principal?.FindFirst(ShopFlowClaims.Role)?.Value;

    public string? Region => Principal?.FindFirst(ShopFlowClaims.Region)?.Value;

    public bool IsInRole(string role) => string.Equals(Role, role, StringComparison.OrdinalIgnoreCase);
}
