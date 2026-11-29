using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.Products;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="Product"/>. Table: <c>Products</c>; price columns <c>Price_Amount</c>, <c>Price_Currency</c>.</summary>
internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Sku).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Category).HasMaxLength(100).IsRequired();
        builder.Property(p => p.CreatedBy).HasMaxLength(256);
        builder.Property(p => p.ModifiedBy).HasMaxLength(256);

        // Money = complex type → Price_Amount decimal(18,2) + Price_Currency char(3) (see ComplexTypeMappingExtensions).
        builder.MapMoney(p => p.Price, "Price");

        // OPTIMISTIC CONCURRENCY (Handbook §14.7, §20.3): SQL Server "rowversion" changes on every UPDATE.
        // EF adds "WHERE Id = @id AND RowVersion = @original" to UPDATE/DELETE. 0 rows affected →
        // DbUpdateConcurrencyException → we turn it into HTTP 409.
        builder.Property(p => p.RowVersion).IsRowVersion();

        // UNIQUE + FILTERED index (Handbook §15.1): SKU must be unique among NON-deleted products only,
        // so a deleted product's SKU can be reused. The filter makes the index smaller, too.
        builder.HasIndex(p => p.Sku)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        // Non-unique index: the product list filters by category.
        builder.HasIndex(p => p.Category);

        // GLOBAL QUERY FILTER (Handbook §14.9): EF Core appends "WHERE IsDeleted = 0" to EVERY query on Products,
        // so soft-deleted rows never show up by accident. Use IgnoreQueryFilters() to see them (e.g. an admin screen).
        builder.HasQueryFilter(p => !p.IsDeleted);

        builder.Ignore(p => p.DomainEvents);
    }
}
