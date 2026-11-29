using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>
/// Shared mapping of our value objects (<see cref="Money"/>, <see cref="Address"/>) so every entity maps them the same way.
/// </summary>
/// <remarks>
/// <para><b>Complex types vs owned types</b> (Handbook §14.9, EF Core 8+):</para>
/// <list type="bullet">
/// <item><b>Owned type</b> (<c>OwnsOne</c>): an ENTITY type that is "owned" by a parent. It has a hidden key, and EF Core
/// tracks it by identity. Two owned instances with equal values are still two different tracked entities, and
/// it can even live in its own table.</item>
/// <item><b>Complex type</b> (<c>ComplexProperty</c>): NOT an entity. It has no key and no identity; it is just a group of
/// columns inside the owner's table, compared by VALUE. That is exactly what a value object is, so it fits
/// <c>Money</c> and <c>Address</c> better, and it supports structs and records
/// (<c>Money</c> is a <c>readonly record struct</c>, Handbook §2.1).</item>
/// <item>Consequence for us: the SQL table has columns like <c>Price_Amount</c> and <c>Price_Currency</c>
/// (no JOIN is needed). Queries can still use <c>p.Price.Amount</c> in LINQ.</item>
/// </list>
/// </remarks>
internal static class ComplexTypeMappingExtensions
{
    /// <summary>Maps a <see cref="Money"/> property to <c>{prefix}_Amount</c> (decimal 18,2) and <c>{prefix}_Currency</c> (char 3).</summary>
    public static EntityTypeBuilder<TEntity> MapMoney<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, Money>> property,
        string columnPrefix)
        where TEntity : class
    {
        return builder.ComplexProperty(property, money =>
        {
            // Money has get-only properties (set by its constructor). EF Core still maps them because we name them
            // explicitly here, and it writes them through their compiler-generated backing fields.
            // decimal(18,2): 16 digits before the point, 2 after. Always give money columns an explicit precision,
            // otherwise SQL Server's default decimal(18,2) may differ from what you expect (and EF warns about it).
            money.Property(m => m.Amount)
                .HasColumnName($"{columnPrefix}_Amount")
                .HasPrecision(18, 2);

            // ISO currency code like "INR": exactly 3 ASCII letters → char(3), no Unicode needed.
            money.Property(m => m.Currency)
                .HasColumnName($"{columnPrefix}_Currency")
                .HasMaxLength(3)
                .IsFixedLength()
                .IsUnicode(false);
        });
    }

    /// <summary>Maps an <see cref="Address"/> record to the columns <c>{prefix}_Line1 … {prefix}_Country</c>.</summary>
    public static EntityTypeBuilder<TEntity> MapAddress<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, Address?>> property,
        string columnPrefix)
        where TEntity : class
    {
        return builder.ComplexProperty(property, address =>
        {
            address.Property(a => a.Line1).HasColumnName($"{columnPrefix}_Line1").HasMaxLength(200);
            address.Property(a => a.City).HasColumnName($"{columnPrefix}_City").HasMaxLength(100);
            address.Property(a => a.State).HasColumnName($"{columnPrefix}_State").HasMaxLength(100);
            address.Property(a => a.PostalCode).HasColumnName($"{columnPrefix}_PostalCode").HasMaxLength(20);
            address.Property(a => a.Country).HasColumnName($"{columnPrefix}_Country").HasMaxLength(100);
        });
    }
}
