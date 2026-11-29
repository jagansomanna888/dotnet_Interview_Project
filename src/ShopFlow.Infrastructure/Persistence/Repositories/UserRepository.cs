using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;

// The namespace ShopFlow.Infrastructure.Email (the e-mail sender folder) hides the type name "Email" here, so we use an alias.
using EmailAddress = ShopFlow.Domain.ValueObjects.Email;

namespace ShopFlow.Infrastructure.Persistence.Repositories;

/// <summary>Write-side access to <see cref="User"/> and <see cref="RefreshToken"/>. Scoped (uses the scoped DbContext).</summary>
public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    // "u.Email == email" compares the converted values: EF Core applies the Email → string value converter
    // to the parameter, so the SQL is "WHERE Email = @p" using the unique index (Handbook §14.9, §15.1).
    public Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

    public Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
        db.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public void Add(User user) => db.Users.Add(user);

    public Task<RefreshToken?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken = default) =>
        db.RefreshTokens.FirstOrDefaultAsync(t => t.Token == token, cancellationToken);

    public void AddRefreshToken(RefreshToken refreshToken) => db.RefreshTokens.Add(refreshToken);
}
