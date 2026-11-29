using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Fills <c>CreatedAtUtc / CreatedBy / ModifiedAtUtc / ModifiedBy</c> automatically on every <c>SaveChanges</c>
/// (Handbook §14.9 "Interceptors"). Business code never has to remember to set them.
/// </summary>
/// <remarks>
/// <para>An interceptor is a hook EF Core calls at a defined moment – here, just before it sends the INSERT/UPDATE
/// statements (cross-cutting concern, like middleware for the database, Handbook §11.2).</para>
/// <para>Who is "the user"? <see cref="ICurrentUser"/> is implemented by the API from the JWT claims. In background work
/// (outbox worker, database seeding) there is no HTTP request, so <c>IsAuthenticated</c> is false and we write "system".</para>
/// <para>Time comes from <see cref="TimeProvider"/>, never <c>DateTime.UtcNow</c>, so tests can fake the clock (Handbook §17.2).</para>
/// </remarks>
public sealed class AuditableEntityInterceptor(TimeProvider timeProvider, ICurrentUser currentUser) : SaveChangesInterceptor
{
    private const string SystemUser = "system";

    // Both the sync and async SaveChanges paths must be overridden, otherwise one of them skips the logic.
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null) return;

        var now = timeProvider.GetUtcNow();
        var actor = ResolveActor();

        // ChangeTracker.Entries<T>() returns only the tracked entities that implement T (Handbook §14.3).
        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            // Switch on the entity state (Handbook §14.3 "entity states", pattern matching §9.2).
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAtUtc = now;
                    entry.Entity.CreatedBy = actor;
                    break;

                // A soft-deleted entity was turned into Modified by SoftDeleteInterceptor, which is registered
                // BEFORE this one, so deletions get a ModifiedAtUtc too.
                case EntityState.Modified:
                    entry.Entity.ModifiedAtUtc = now;
                    entry.Entity.ModifiedBy = actor;
                    // Safety net: a full "Modified" state marks every column as changed – never overwrite creation info.
                    entry.Property(nameof(IAuditableEntity.CreatedAtUtc)).IsModified = false;
                    entry.Property(nameof(IAuditableEntity.CreatedBy)).IsModified = false;
                    break;
            }
        }
    }

    // Email is friendlier in an audit column than a Guid; fall back to the id, then to "system".
    private string ResolveActor() =>
        currentUser.IsAuthenticated
            ? currentUser.Email ?? currentUser.UserId?.ToString() ?? SystemUser
            : SystemUser;
}
