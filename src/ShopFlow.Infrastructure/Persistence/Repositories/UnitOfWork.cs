using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Common.Exceptions;

namespace ShopFlow.Infrastructure.Persistence.Repositories;

/// <summary>
/// Unit of Work (Handbook §3.5): "commit everything that changed, as ONE database transaction".
/// <see cref="DbContext.SaveChangesAsync(CancellationToken)"/> already wraps all pending changes in a single transaction,
/// so this class mainly hides EF Core from the Application layer and translates EF exceptions.
/// </summary>
/// <remarks>Lifetime: SCOPED – it must share the SAME <see cref="AppDbContext"/> instance as the repositories of the request (Handbook §11.3).</remarks>
public sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Handbook §8.2 – "throw vs throw ex" and InnerException: we throw a NEW, layer-neutral exception but pass
            // the original as inner exception, so the stack trace and the SQL details are not lost in the logs.
            // (Application/API must not depend on EF Core types, Handbook §18.1.)
            throw new ConcurrencyConflictException(
                "The record was modified by someone else. Reload it and try again.", ex);
        }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        // Handbook §14.6 – explicit transactions + connection resiliency.
        // We configured EnableRetryOnFailure (retry on transient SQL errors, e.g. Azure SQL failover).
        // A retrying execution strategy REFUSES user-started transactions unless the whole "begin … commit" block
        // is executed through the strategy. The strategy can then re-run the block from the start if a transient
        // error happens half way (that is also why the block must be safe to repeat).
        var strategy = db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async ct =>
        {
            // The strategy may run this lambda AGAIN after a transient failure. The change tracker still holds the entities
            // from the failed attempt (e.g. a product whose stock was already reduced, an order already "Added").
            // Without Clear() the retry would load/modify them a second time and apply the changes twice
            // (RemoveStock twice, duplicate Add). Therefore each attempt starts with an EMPTY tracker, and the operation
            // must load the entities it needs INSIDE the delegate.
            db.ChangeTracker.Clear();

            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var result = await operation(ct);

            await transaction.CommitAsync(ct);   // leaving the block without Commit rolls back (DisposeAsync)
            return result;
        }, cancellationToken);
    }
}
