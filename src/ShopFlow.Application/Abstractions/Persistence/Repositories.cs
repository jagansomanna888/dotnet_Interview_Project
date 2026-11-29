using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Abstractions.Persistence;

// =====================================================================================
//  WRITE side (commands) uses Repository + Unit of Work (Handbook §3.5).
//
//  The INTERFACES live here in Application; the CLASSES live in Infrastructure.
//  That is Dependency Inversion (Handbook §3.1 "D", §18.1): the business layer
//  does not know EF Core exists, and unit tests can mock these interfaces.
//
//  Note: repositories do NOT call SaveChanges. The handler decides when the whole
//  unit of work is committed, so several changes are saved in ONE transaction.
// =====================================================================================

public interface IOrderRepository
{
    /// <summary>Loads an order WITH its items (tracked, so changes are saved).</summary>
    Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(Order order);
}

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Loads many products in ONE query (avoids N+1, Handbook §14.5).</summary>
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken = default);

    void Add(Product product);

    /// <summary>Marks for deletion. The soft-delete interceptor turns it into an UPDATE (IsDeleted = 1).</summary>
    void Remove(Product product);

    /// <summary>
    /// Tells EF Core which RowVersion the CLIENT last saw. If the row changed since then,
    /// SaveChanges throws a concurrency exception → HTTP 409 (Handbook §14.7).
    /// </summary>
    void SetExpectedRowVersion(Product product, byte[] rowVersion);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default);
    Task<bool> EmailExistsAsync(Email email, CancellationToken cancellationToken = default);
    void Add(User user);

    Task<RefreshToken?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken = default);
    void AddRefreshToken(RefreshToken refreshToken);
}

/// <summary>
/// Unit of Work: commits all tracked changes as ONE database transaction (Handbook §3.5, §14.6).
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Saves changes. Throws <c>ConcurrencyConflictException</c> on a RowVersion clash.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="operation"/> inside an explicit transaction, with SQL retry support.
    /// Needed when we call SaveChanges more than once or mix EF Core with raw SQL (Handbook §14.6).
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);
}
