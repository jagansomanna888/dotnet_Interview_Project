using System.ComponentModel.DataAnnotations;

namespace ShopFlow.Infrastructure.Authentication;

/// <summary>
/// Settings of the "Jwt" configuration section (appsettings.json, user-secrets, environment variables).
/// </summary>
/// <remarks>
/// <para><b>Options pattern</b> (Handbook §11.5): strongly typed settings instead of <c>configuration["Jwt:Issuer"]</c> strings
/// scattered around the code. They are validated with DataAnnotations and <c>ValidateOnStart()</c>, so a missing or too short
/// signing key makes the app fail at STARTUP and not at the first login (fail fast).</para>
/// <para>The signing key is a secret: keep it in user-secrets / Key Vault, never in git (Handbook §13.6, §19.2).</para>
/// </remarks>
public sealed class JwtOptions
{
    /// <summary>Name of the configuration section: <c>"Jwt"</c>.</summary>
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>Secret for HMAC-SHA256. At least 32 characters = 256 bits, the size of the hash output.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 30;

    [Range(1, 365)]
    public int RefreshTokenDays { get; set; } = 7;
}
