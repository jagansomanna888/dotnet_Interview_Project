using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Persistence;

/// <summary>
/// Fallback <see cref="ICurrentUser"/> that means "nobody is logged in" (background jobs, tools, tests).
/// </summary>
/// <remarks>
/// The API registers the real implementation (reads the JWT claims of the HTTP request). We register this one with
/// <c>TryAddScoped</c> so the interceptors can always be constructed, even when Infrastructure is used without the API
/// (the audit columns then say "system"). A later registration by the API wins (last registration wins, Handbook §11.3).
/// </remarks>
internal sealed class SystemCurrentUser : ICurrentUser
{
    public bool IsAuthenticated => false;
    public Guid? UserId => null;
    public string? Email => null;
    public string? Role => null;
    public string? Region => null;
    public bool IsInRole(string role) => false;
}
