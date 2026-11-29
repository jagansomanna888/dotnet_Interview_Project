using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Infrastructure.Persistence.Queries;

/// <summary>
/// READ side for orders (CQRS, Handbook §18.3): projections straight into DTOs, no change tracking.
/// Shows a compiled query, IQueryable composition, split-query awareness and keyset pagination.
/// </summary>
/// <remarks>Lifetime: SCOPED (uses the scoped DbContext, Handbook §11.3).</remarks>
public sealed class OrderQueries(AppDbContext db) : IOrderQueries
{
    // ------------------------------------------------------------------------------------------------------------
    // COMPILED QUERY (Handbook §14.9)
    // Normally EF Core translates the LINQ expression tree to SQL on EVERY call (it caches part of the work,
    // but still walks the tree and computes a cache key). EF.CompileAsyncQuery does that work ONCE and stores the
    // result in a static delegate; each call then only binds the parameter and runs the SQL.
    // Use it for very hot queries like "get one order by id". Rules: the lambda must be a pure query expression,
    // the delegate must be static (compiled once per process), and the DbContext is passed in as a parameter.
    //
    // The terminal operator inside is the SYNC FirstOrDefault(): the compiled delegate still executes
    // asynchronously and returns Task<T>. Items are loaded inside the SAME select (a correlated sub-select per order),
    // so there is one round trip and no N+1 (Handbook §14.5). With only ONE child collection there is no cartesian
    // explosion either; with two or more collections you would add .AsSplitQuery().
    // ------------------------------------------------------------------------------------------------------------
    private static readonly Func<AppDbContext, Guid, Task<OrderDetailsRow?>> GetDetailsCompiled =
        EF.CompileAsyncQuery((AppDbContext context, Guid id) =>
            context.Orders
                .AsNoTracking()
                .Where(o => o.Id == id)
                .Select(o => new OrderDetailsRow(
                    o.Id, o.OrderNumber, o.CustomerId, o.Status, o.Region,
                    o.ShippingAddress.Line1, o.ShippingAddress.City, o.ShippingAddress.State,
                    o.ShippingAddress.PostalCode, o.ShippingAddress.Country,
                    o.Items
                        .Select(i => new OrderItemDto(
                            i.ProductId, i.ProductName, i.UnitPrice.Amount, i.Quantity, i.UnitPrice.Amount * i.Quantity))
                        .ToList(),
                    o.Subtotal.Amount, o.DiscountCode, o.DiscountAmount.Amount, o.Total.Amount, o.Currency,
                    o.PaymentReference, o.CancellationReason,
                    o.CreatedAtUtc, o.PlacedAtUtc, o.PaidAtUtc, o.ShippedAtUtc, o.CancelledAtUtc))
                .FirstOrDefault());

    public async Task<OrderDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Compiled delegates of this overload take no CancellationToken. WaitAsync lets the CALLER stop waiting when the
        // request is cancelled (the database call may finish in the background, which is harmless for a read).
        var row = await GetDetailsCompiled(db, id).WaitAsync(cancellationToken);
        return row is null ? null : ToDetailsDto(row);
    }

    public async Task<PagedResult<OrderSummaryDto>> SearchAsync(
        OrderSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        // IQueryable<T> vs IEnumerable<T> (Handbook §4.2):
        //  * IQueryable keeps the filters as an EXPRESSION TREE that EF Core turns into ONE SQL statement.
        //  * If we had typed IEnumerable<Order> here, every Where would run in C# AFTER loading the whole table.
        // Composing conditionally means we add a WHERE only when the caller asked for it.
        IQueryable<Order> query = db.Orders.AsNoTracking();

        if (criteria.CustomerId is { } customerId)
            query = query.Where(o => o.CustomerId == customerId);

        if (!string.IsNullOrWhiteSpace(criteria.Region))
        {
            var region = criteria.Region.Trim();
            query = query.Where(o => o.Region == region);          // supported by IX (Region, Status), Handbook §15.1
        }

        if (!string.IsNullOrWhiteSpace(criteria.Status))
        {
            // The API sends a string; parse it to the enum so EF applies the enum → string value converter.
            if (!Enum.TryParse<OrderStatus>(criteria.Status, ignoreCase: true, out var status))
                return new PagedResult<OrderSummaryDto>([], 0, Math.Max(1, criteria.Page), Math.Clamp(criteria.PageSize, 1, 100));

            query = query.Where(o => o.Status == status);
        }

        if (criteria.FromUtc is { } from) query = query.Where(o => o.CreatedAtUtc >= from);
        if (criteria.ToUtc is { } to) query = query.Where(o => o.CreatedAtUtc <= to);

        var page = Math.Max(1, criteria.Page);
        var pageSize = Math.Clamp(criteria.PageSize, 1, 100);

        var totalCount = await query.CountAsync(cancellationToken);

        // The projection uses o.Items.Count (a COUNT sub-select) and does NOT include the item rows, so there is no
        // collection JOIN and therefore no cartesian explosion → AsSplitQuery is not needed here (Handbook §14.5).
        var rows = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ThenByDescending(o => o.Id)       // unique tie-breaker → stable pages
            .Skip((page - 1) * pageSize)       // OFFSET pagination: simple, but slow on deep pages (Handbook §12.10)
            .Take(pageSize)
            .Select(SummaryProjection)
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderSummaryDto>(rows.Select(ToSummaryDto).ToList(), totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<OrderSummaryDto>> GetFeedAsync(
        Guid customerId, DateTimeOffset? beforeCreatedAtUtc, Guid? beforeId, int pageSize,
        CancellationToken cancellationToken = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);

        // Only orders the customer has confirmed; drafts (never placed) are not part of their history.
        IQueryable<Order> query = db.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId && o.PlacedAtUtc != null);

        // KEYSET (cursor) pagination (Handbook §12.10): instead of "skip N rows" we say "continue AFTER the last row you saw".
        // SQL Server seeks straight to that position in the index IX (CustomerId, CreatedAtUtc DESC, Id DESC)
        // (Handbook §15.1), so page 1000 costs the same as page 1.
        // Two columns are compared because many orders can share one timestamp; Id is the unique tie-breaker.
        //
        // Guid.CompareTo is translated by EF Core to a SQL "<" on uniqueidentifier. SQL Server sorts GUIDs in its own byte
        // order (not the same as .NET's), but BOTH the ORDER BY and this comparison run inside SQL Server, so they agree.
        // (Never compare the GUIDs in C# and sort them in SQL – that mix would skip or repeat rows.)
        if (beforeCreatedAtUtc is { } beforeAt && beforeId is { } beforeIdValue)
        {
            query = query.Where(o =>
                o.CreatedAtUtc < beforeAt ||
                (o.CreatedAtUtc == beforeAt && o.Id.CompareTo(beforeIdValue) < 0));
        }

        var rows = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ThenByDescending(o => o.Id)
            .Take(pageSize)
            .Select(SummaryProjection)
            .ToListAsync(cancellationToken);

        return rows.Select(ToSummaryDto).ToList();
    }

    // ------------------------------------------------------------------------------------------------------------
    // Shared projection + in-memory mapping.
    // The enum Status is selected as the enum and converted with ToString() AFTER the query, because enum.ToString()
    // on a value-converted column is not something we want to depend on inside SQL translation.
    // ------------------------------------------------------------------------------------------------------------
    private static readonly Expression<Func<Order, OrderSummaryRow>> SummaryProjection = o =>
        new OrderSummaryRow(
            o.Id, o.OrderNumber, o.CustomerId, o.Status, o.Region,
            o.Total.Amount, o.Currency, o.Items.Count, o.CreatedAtUtc, o.PlacedAtUtc);

    private static OrderSummaryDto ToSummaryDto(OrderSummaryRow r) =>
        new(r.Id, r.OrderNumber, r.CustomerId, r.Status.ToString(), r.Region,
            r.Total, r.Currency, r.ItemCount, r.CreatedAtUtc, r.PlacedAtUtc);

    private static OrderDetailsDto ToDetailsDto(OrderDetailsRow r) =>
        new(r.Id, r.OrderNumber, r.CustomerId, r.Status.ToString(), r.Region,
            new AddressDto(r.AddressLine1, r.AddressCity, r.AddressState, r.AddressPostalCode, r.AddressCountry),
            r.Items,
            r.Subtotal, r.DiscountCode, r.DiscountAmount, r.Total, r.Currency,
            r.PaymentReference, r.CancellationReason,
            r.CreatedAtUtc, r.PlacedAtUtc, r.PaidAtUtc, r.ShippedAtUtc, r.CancelledAtUtc);
}

/// <summary>Columns selected for the order list. Internal helper shape between SQL and the DTO.</summary>
internal sealed record OrderSummaryRow(
    Guid Id, string OrderNumber, Guid CustomerId, OrderStatus Status, string Region,
    decimal Total, string Currency, int ItemCount, DateTimeOffset CreatedAtUtc, DateTimeOffset? PlacedAtUtc);

/// <summary>Columns (and the items) selected for the order details. Internal helper shape between SQL and the DTO.</summary>
internal sealed record OrderDetailsRow(
    Guid Id, string OrderNumber, Guid CustomerId, OrderStatus Status, string Region,
    string AddressLine1, string AddressCity, string AddressState, string AddressPostalCode, string AddressCountry,
    List<OrderItemDto> Items,
    decimal Subtotal, string? DiscountCode, decimal DiscountAmount, decimal Total, string Currency,
    string? PaymentReference, string? CancellationReason,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? PlacedAtUtc, DateTimeOffset? PaidAtUtc,
    DateTimeOffset? ShippedAtUtc, DateTimeOffset? CancelledAtUtc);
