using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;
using ShopFlow.Domain.Products;

namespace ShopFlow.Infrastructure.Persistence.Queries;

/// <summary>
/// READ side (CQRS, Handbook §18.3) for products: queries go straight from SQL to DTOs and never load full entities.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>AsNoTracking</c>: no change tracking → less memory and CPU for read-only data (Handbook §14.3).</item>
/// <item><c>Select</c> projection: SQL selects only the columns the DTO needs (Handbook §14.4 "projection").</item>
/// <item>Lifetime: SCOPED (uses the scoped DbContext, Handbook §11.3).</item>
/// </list>
/// </remarks>
public sealed class ProductQueries(AppDbContext db) : IProductQueries
{
    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)          // the soft-delete query filter is added automatically
            .Select(ProjectToRow)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<PagedResult<ProductDto>> ListAsync(ProductFilter filter, CancellationToken cancellationToken = default)
    {
        // IQueryable<T> builds an expression tree; NOTHING runs on the database until ToListAsync/CountAsync (Handbook §4.2, §5.6).
        // Each "if" below just adds one more WHERE condition to the same future SQL statement.
        IQueryable<Product> query = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            // The value is sent as a SQL PARAMETER, never concatenated into the SQL text (SQL injection, Handbook §13.5).
            query = query.Where(p => p.Name.Contains(search) || p.Sku.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim();
            query = query.Where(p => p.Category == category);   // uses the index on Category (Handbook §15.1)
        }

        if (filter.MinPrice is { } min) query = query.Where(p => p.Price.Amount >= min);
        if (filter.MaxPrice is { } max) query = query.Where(p => p.Price.Amount <= max);

        // Count BEFORE Skip/Take, with the same filters, to know the total number of pages.
        var totalCount = await query.CountAsync(cancellationToken);

        // Dynamic sorting with a switch expression on a tuple (Handbook §9.2). Every branch has the same type
        // (IOrderedQueryable<Product>), so the compiler accepts it. Unknown values fall back to "name":
        // we never put user text into the query, so no injection is possible (Handbook §13.5).
        var ordered = (filter.SortBy.Trim().ToLowerInvariant(), filter.Descending) switch
        {
            ("price", false) => query.OrderBy(p => p.Price.Amount),
            ("price", true) => query.OrderByDescending(p => p.Price.Amount),
            ("stock", false) => query.OrderBy(p => p.StockQuantity),
            ("stock", true) => query.OrderByDescending(p => p.StockQuantity),
            (_, true) => query.OrderByDescending(p => p.Name),
            _ => query.OrderBy(p => p.Name)
        };

        // Offset pagination (Handbook §12.10). ThenBy(Id) makes the order fully unique, otherwise rows with equal
        // sort values could appear on two pages or on none.
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);   // never let a client ask for 1,000,000 rows (Handbook §20.1)

        var rows = await ordered
            .ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ProjectToRow)
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductDto>(rows.Select(ToDto).ToList(), totalCount, page, pageSize);
    }

    // A reusable projection expression. It must stay an Expression<Func<..>> (not a normal method) so EF Core
    // can translate it to SQL (Handbook §5.1 delegates vs expression trees).
    private static readonly System.Linq.Expressions.Expression<Func<Product, ProductRow>> ProjectToRow = p =>
        new ProductRow(p.Id, p.Name, p.Sku, p.Category, p.Description, p.Price.Amount, p.Price.Currency,
            p.StockQuantity, p.RowVersion);

    // Convert.ToBase64String cannot be translated to SQL, so the last step happens in memory, after the query.
    private static ProductDto ToDto(ProductRow r) =>
        new(r.Id, r.Name, r.Sku, r.Category, r.Description, r.Price, r.Currency, r.StockQuantity,
            Convert.ToBase64String(r.RowVersion));
}

/// <summary>Intermediate row shape: exactly the columns we select from SQL. Internal – not part of the API.</summary>
internal sealed record ProductRow(
    Guid Id, string Name, string Sku, string Category, string? Description,
    decimal Price, string Currency, int StockQuantity, byte[] RowVersion);
