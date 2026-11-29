using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Infrastructure.Persistence.Repositories;

/// <summary>
/// Write-side access to <see cref="Order"/> aggregates (Repository pattern, Handbook §3.5).
/// It only loads and adds; it never calls <c>SaveChanges</c> – the Unit of Work does (see <see cref="UnitOfWork"/>).
/// </summary>
/// <remarks>Lifetime: SCOPED, because it uses the scoped <see cref="AppDbContext"/> (Handbook §11.3).</remarks>
public sealed class OrderRepository(AppDbContext db) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Orders
            // EAGER LOADING (Handbook §14.4): the Order aggregate must always be loaded together with its items,
            // because Order methods (Cancel, totals) work on them. One extra query, no lazy-loading surprises.
            .Include(o => o.Items)
            // AsSplitQuery (Handbook §14.5): without it EF builds ONE query with a JOIN, which repeats every order column
            // for every item row (cartesian explosion when you Include several collections).
            // With split query EF runs two simple queries (orders, then items). For a single Order + one collection both
            // are fine; the habit matters once an aggregate has two or more child collections.
            .AsSplitQuery()
            // TRACKING query (no AsNoTracking): we want EF Core to notice the changes the handler makes (Handbook §14.3).
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    // Add only marks the order (and its items) as "Added" in the change tracker. The INSERT runs at SaveChanges.
    public void Add(Order order) => db.Orders.Add(order);
}
