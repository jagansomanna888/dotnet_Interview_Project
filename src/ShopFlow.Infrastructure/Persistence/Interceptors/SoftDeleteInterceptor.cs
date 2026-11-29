using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopFlow.Domain.Common;

namespace ShopFlow.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Turns a physical DELETE into an UPDATE that sets <c>IsDeleted = 1</c> (soft delete, Handbook §14.9).
/// Together with the global query filter on <c>Products</c> the row simply "disappears" from every query,
/// but the data stays for audits and old orders.
/// </summary>
/// <remarks>
/// Flow: <c>repository.Remove(product)</c> → entity state = Deleted → this interceptor changes the state to
/// Modified and sets the flags → EF Core generates an UPDATE instead of a DELETE.
/// </remarks>
public sealed class SoftDeleteInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
{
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

        // ToList(): we change entity states inside the loop, which would break a lazy enumeration of the tracker
        // ("collection was modified"). Materialising first is the safe habit (Handbook §5.6 deferred execution).
        var deleted = context.ChangeTracker.Entries<ISoftDeletable>()
            .Where(e => e.State == EntityState.Deleted)
            .ToList();

        foreach (var entry in deleted)
        {
            entry.State = EntityState.Modified;       // DELETE → UPDATE
            entry.Entity.IsDeleted = true;
            entry.Entity.DeletedAtUtc = now;
        }
    }
}
