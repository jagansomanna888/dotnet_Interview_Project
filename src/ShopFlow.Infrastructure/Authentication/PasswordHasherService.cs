using Microsoft.AspNetCore.Identity;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Infrastructure.Authentication;

/// <summary>
/// Hashes and verifies passwords with the ASP.NET Core Identity <see cref="PasswordHasher{TUser}"/> (Handbook §13.6).
/// </summary>
/// <remarks>
/// <para><b>Never store or log plain passwords. Never use a fast hash (MD5, SHA-256) for passwords.</b></para>
/// <para>The Identity hasher uses <b>PBKDF2</b> (HMAC-SHA512, 100,000 iterations in Identity v3 format; the count is raised in newer
/// .NET versions): the hash is deliberately SLOW, so an attacker who steals the table can only try a few
/// guesses per second. A random 128-bit SALT is generated per password and stored inside the hash string,
/// so two users with the same password get different hashes and rainbow tables are useless.</para>
/// <para>We wrap it behind <see cref="IPasswordHasher"/> so Application does not depend on ASP.NET Identity (Handbook §18.1)
/// and so tests can swap in a fake. Lifetime: SINGLETON – the hasher is stateless and thread-safe (Handbook §11.3).</para>
/// </remarks>
public sealed class PasswordHasherService : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new();

    // The Identity hasher has a "user" parameter for custom subclasses; the default implementation ignores it.
    private static readonly object NoUser = new();

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string hashedPassword, string providedPassword)
    {
        var result = _hasher.VerifyHashedPassword(NoUser, hashedPassword, providedPassword);

        // SuccessRehashNeeded = password is right, but the stored hash uses older/weaker settings.
        // (A full implementation would save a fresh hash here.) Both mean "password is correct".
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}
