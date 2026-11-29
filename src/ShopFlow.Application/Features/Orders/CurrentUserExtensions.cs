using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Users;

namespace ShopFlow.Application.Features.Orders;

/// <summary>Extension methods (Handbook §5.4) that keep the role checks of the order handlers readable and identical everywhere.</summary>
internal static class CurrentUserExtensions
{
    /// <summary>Managers and admins may see and handle other people's orders.</summary>
    public static bool IsStaff(this ICurrentUser user) =>
        user.IsInRole(Roles.Admin) || user.IsInRole(Roles.Manager);

    /// <summary>
    /// Resource-based check (Handbook §13.3): does the caller own the resource? (callers combine it with <see cref="IsStaff"/> for staff access).
    /// Broken access control (OWASP #1) happens when this check is forgotten (Handbook §13.5).
    /// </summary>
    public static bool Owns(this ICurrentUser user, Guid ownerId) =>
        user.UserId is { } id && id == ownerId;
}
