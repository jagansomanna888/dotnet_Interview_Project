using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Users;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>
/// Table mapping of the <see cref="Order"/> aggregate. Table: <c>Orders</c>.
/// Complex-type columns: <c>ShippingAddress_*</c>, <c>Subtotal_Amount/_Currency</c>, <c>DiscountAmount_Amount/_Currency</c>,
/// <c>Total_Amount/_Currency</c>.
/// </summary>
internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.OrderNumber).HasMaxLength(40).IsRequired();
        builder.HasIndex(o => o.OrderNumber).IsUnique();

        // VALUE CONVERSION enum → string (Handbook §14.9): the table contains 'Paid' instead of 1.
        // Readable in SQL, and re-ordering the enum later cannot corrupt existing rows.
        builder.Property(o => o.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(o => o.Region).HasMaxLength(20).IsRequired();
        builder.Property(o => o.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(o => o.DiscountCode).HasMaxLength(50);
        builder.Property(o => o.PaymentReference).HasMaxLength(100);
        builder.Property(o => o.CancellationReason).HasMaxLength(500);
        builder.Property(o => o.CreatedBy).HasMaxLength(256);
        builder.Property(o => o.ModifiedBy).HasMaxLength(256);

        // Value objects as complex types (Handbook §14.9) – the columns live inside the Orders table.
        builder.MapAddress(o => o.ShippingAddress, "ShippingAddress");
        builder.MapMoney(o => o.Subtotal, "Subtotal");
        builder.MapMoney(o => o.DiscountAmount, "DiscountAmount");
        builder.MapMoney(o => o.Total, "Total");

        // Optimistic concurrency: two people shipping/cancelling the same order → the second gets 409 (Handbook §14.7).
        builder.Property(o => o.RowVersion).IsRowVersion();

        // ---------------------------------------------------------------- relationships
        // One order has many items. The domain class exposes IReadOnlyCollection<OrderItem> backed by the private
        // field "_items" (encapsulation, Handbook §2.2). We tell EF Core to read and fill that FIELD and not the property,
        // otherwise it could not add items to a read-only view.
        builder.HasMany(o => o.Items)
            .WithOne()
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);   // an item cannot exist without its order

        builder.Navigation(o => o.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Customer FK. No navigation property in the domain, so we use the generic HasOne<User>().
        // Restrict: never delete a user who has orders.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(o => o.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // ---------------------------------------------------------------- indexes (Handbook §15.1)
        // "My orders, newest first" is the most frequent query (OrderQueries.GetFeedAsync, keyset pagination §12.10):
        //   WHERE CustomerId = @c AND (CreatedAtUtc < @t OR (CreatedAtUtc = @t AND Id < @id))
        //   ORDER BY CreatedAtUtc DESC, Id DESC
        // Composite index column ORDER matters: equality column first (CustomerId), then the sort column.
        // Declaring CreatedAtUtc and Id as DESC lets SQL Server read the index in the exact ORDER BY order,
        // so it needs no sort step and can stop after "pageSize" rows.
        builder.HasIndex(o => new { o.CustomerId, o.CreatedAtUtc, o.Id })
            .IsDescending(false, true, true);

        // Dashboards filter by region and status ("all Paid orders in the South").
        builder.HasIndex(o => new { o.Region, o.Status });

        // Not columns: DomainEvents is an in-memory list; IsPlaced is computed from PlacedAtUtc.
        builder.Ignore(o => o.DomainEvents);
        builder.Ignore(o => o.IsPlaced);
    }
}
