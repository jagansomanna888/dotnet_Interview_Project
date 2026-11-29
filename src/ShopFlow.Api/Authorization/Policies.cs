namespace ShopFlow.Api.Authorization;

/// <summary>
/// Central list of authorization policy names, so attributes such as
/// <c>[Authorize(Policy = Policies.AdminOnly)]</c> never contain a mistyped string (Handbook §13.3).
/// </summary>
public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string ManagerOrAdmin = "ManagerOrAdmin";
    public const string CustomerOnly = "CustomerOnly";

    /// <summary>Resource-based policy: needs the order itself, so it is used with <c>IAuthorizationService</c> (Handbook §13.3).</summary>
    public const string SameRegion = "SameRegion";
}

// Role names come from the Domain (ShopFlow.Domain.Users.Roles) – one source of truth for the whole app.
