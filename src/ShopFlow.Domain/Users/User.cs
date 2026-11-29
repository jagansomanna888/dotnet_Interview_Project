using ShopFlow.Domain.Common;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.Users;

/// <summary>Role names. <c>const</c> = fixed at compile time (Handbook §1.5).</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Customer = "Customer";

    /// <summary>Collection expression into an array (C# 12, Handbook §9.6).</summary>
    public static readonly string[] All = [Admin, Manager, Customer];
}

/// <summary>
/// A person who can log in: a customer, a regional manager or an admin.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>We store only a salted <b>password hash</b>, never the password (Handbook §13.6).</item>
/// <item><see cref="Region"/> powers resource-based authorization:
/// "a manager can only ship orders from their own region" (Handbook §13.3).</item>
/// <item>Properties use <c>private set</c> – state changes only through methods (encapsulation).</item>
/// </list>
/// </remarks>
public sealed class User : AggregateRoot, IAuditableEntity
{
    // EF Core needs a parameterless constructor; private keeps it out of business code.
    private User() { }

    public Email Email { get; private set; } = null!;
    public string FullName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Role { get; private set; } = Roles.Customer;
    public string Region { get; private set; } = "South";

    // IAuditableEntity – filled by the EF Core interceptor.
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public string? ModifiedBy { get; set; }

    /// <summary>Factory method: the only way to create a valid user (Factory pattern, Handbook §3.3).</summary>
    public static User Create(Email email, string fullName, string passwordHash, string role, string region)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        // "is not" pattern + Contains on an array.
        if (!Roles.All.Contains(role))
            throw new ArgumentException($"Unknown role '{role}'.", nameof(role));

        return new User
        {
            Email = email,
            FullName = fullName.Trim(),
            PasswordHash = passwordHash,
            Role = role,
            Region = region
        };
    }

    public void ChangePasswordHash(string newHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newHash);
        PasswordHash = newHash;
    }
}

/// <summary>
/// A long-lived token used ONLY to get a new short-lived access token (Handbook §13.2:
/// "Access token vs refresh token"). Stored in the database so it can be revoked on logout.
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken() { }

    public Guid UserId { get; private set; }
    public string Token { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }

    /// <summary>Expression-bodied, computed property – not stored in the database.</summary>
    public bool IsActive(DateTimeOffset nowUtc) => RevokedAtUtc is null && nowUtc < ExpiresAtUtc;

    public static RefreshToken Issue(Guid userId, string token, DateTimeOffset expiresAtUtc) =>
        new() { UserId = userId, Token = token, ExpiresAtUtc = expiresAtUtc };

    /// <summary>Logout = revoke. A JWT itself cannot be deleted, so we kill the refresh token.</summary>
    public void Revoke(DateTimeOffset nowUtc) => RevokedAtUtc ??= nowUtc;   // ??= assigns only if null (Handbook §1.6)
}
