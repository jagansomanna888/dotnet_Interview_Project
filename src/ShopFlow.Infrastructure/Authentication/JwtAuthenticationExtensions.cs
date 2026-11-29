using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Authentication;

/// <summary>
/// Registers JWT bearer authentication, configured from <see cref="JwtOptions"/> (Handbook §13.1, §13.2).
/// </summary>
/// <remarks>
/// Authentication = "who are you?" (answered by validating the token → HTTP 401 when it fails).
/// Authorization = "what may you do?" (policies/roles → HTTP 403). The authorization POLICIES are registered by the API.
/// The middleware order <c>UseAuthentication()</c> BEFORE <c>UseAuthorization()</c> is set in Program.cs (Handbook §11.2).
/// </remarks>
public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();   // options are filled in below, AFTER the validated JwtOptions are available

        // Configure<TDep> gives us another registered service (IOptions<JwtOptions>) while configuring JwtBearerOptions.
        // This runs lazily when the options are first used, so it sees the final configuration values,
        // e.g. a signing key overridden by an environment variable in a test (Handbook §11.4, §11.5).
        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // true (default) would rename short claim names, e.g. "role" → ClaimTypes.Role (a long URL-like string),
                // "sub" → ClaimTypes.NameIdentifier. We use the short names from ShopFlowClaims everywhere, so we switch it OFF.
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    // Every check below closes one attack: a token from another app, from another issuer,
                    // an expired one, or one signed with a different key.
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),

                    // Default skew is 5 minutes (tolerates clock differences between servers). 1 minute makes expiry stricter.
                    ClockSkew = TimeSpan.FromMinutes(1),

                    // Tell ASP.NET which claims mean "user name" and "role": User.Identity.Name and [Authorize(Roles = "Admin")] then work.
                    NameClaimType = ShopFlowClaims.FullName,
                    RoleClaimType = ShopFlowClaims.Role
                };
            });

        return services;
    }
}
