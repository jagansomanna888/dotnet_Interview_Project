using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Products;

namespace ShopFlow.Infrastructure.Persistence.Repositories;

/// <summary>Write-side access to <see cref="Product"/> (Repository pattern, Handbook §3.5). Scoped (uses the scoped DbContext).</summary>
public sealed class ProductRepository(AppDbContext db) : IProductRepository
{
    // The global query filter (IsDeleted = 0) is applied automatically to all queries below (Handbook §14.9).
    public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        // Handbook §14.5 – N+1 problem: calling GetByIdAsync in a loop would send ONE query PER product.
        // "Where(ids.Contains)" becomes a single "WHERE Id IN (...)" query, whatever the number of ids.
        var idArray = ids.ToArray();   // plain array = a collection shape EF Core always knows how to parameterise
        return await db.Products
            .Where(p => idArray.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> SkuExistsAsync(string sku, CancellationToken cancellationToken = default)
    {
        // Product.Create stores SKUs trimmed + upper-case, so we normalise the same way before comparing.
        var normalised = sku.Trim().ToUpperInvariant();
        // AnyAsync → "SELECT CASE WHEN EXISTS(...)": stops at the first match; cheaper than CountAsync > 0 (Handbook §5.6).
        return db.Products.AnyAsync(p => p.Sku == normalised, cancellationToken);
    }

    public void Add(Product product) => db.Products.Add(product);

    // State becomes Deleted here; SoftDeleteInterceptor changes it to an UPDATE (IsDeleted = 1) in SaveChanges.
    public void Remove(Product product) => db.Products.Remove(product);

    public void SetExpectedRowVersion(Product product, byte[] rowVersion)
    {
        // Handbook §14.7 – optimistic concurrency. The entity was just loaded, so its "original" RowVersion is the
        // CURRENT database value. We overwrite the ORIGINAL value with what the client saw when it opened the edit form.
        // EF then emits "UPDATE ... WHERE Id = @id AND RowVersion = @clientRowVersion".
        // If someone else saved in between, 0 rows match → DbUpdateConcurrencyException (→ HTTP 409).
        db.Entry(product).Property(p => p.RowVersion).OriginalValue = rowVersion;
    }
}
