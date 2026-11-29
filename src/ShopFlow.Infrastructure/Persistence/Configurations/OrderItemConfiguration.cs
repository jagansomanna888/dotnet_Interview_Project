using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="OrderItem"/>. Table: <c>OrderItems</c>; price columns <c>UnitPrice_Amount</c>, <c>UnitPrice_Currency</c>.</summary>
internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.ProductName).HasMaxLength(200).IsRequired();
        builder.Property(i => i.Quantity).IsRequired();
        builder.MapMoney(i => i.UnitPrice, "UnitPrice");

        // The foreign key OrderId (and its index) is configured on the Order side (HasMany/WithOne).
        // ProductId is a plain column ("snapshot" design): no FK to Products, because products can be soft-deleted
        // while old orders must keep their lines (and a FK to an entity with a query filter causes EF warnings).
        builder.HasIndex(i => i.ProductId);

        // LineTotal is computed from UnitPrice * Quantity in C#; it is not stored.
        builder.Ignore(i => i.LineTotal);
    }
}
