using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.Users;
using EmailAddress = ShopFlow.Domain.ValueObjects.Email;   // using alias (Handbook §9.7): a clear local name for the Email value object

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="User"/> (Fluent API, Handbook §14.1). Table: <c>Users</c>.</summary>
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        // Explicit table name: the Dapper report SQL refers to these names (Handbook §14.8).
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        // The domain generates the Guid (Entity.Id = Guid.CreateVersion7()). ValueGeneratedNever tells EF Core
        // "never generate or overwrite it" – and makes EF treat a new entity added to a tracked graph as INSERT.
        builder.Property(u => u.Id).ValueGeneratedNever();

        // VALUE CONVERSION (Handbook §14.9): the domain uses the value object Email, the column is a plain nvarchar.
        // FromTrusted skips validation because data in the database was validated when it was written.
        builder.Property(u => u.Email)
            .HasConversion(e => e.Value, v => EmailAddress.FromTrusted(v))
            .HasMaxLength(256)
            .IsRequired();

        // UNIQUE index: the database itself guarantees "one account per email", even when two requests race
        // (an application-level "exists?" check alone is not safe, Handbook §15.1).
        builder.HasIndex(u => u.Email).IsUnique();

        builder.Property(u => u.FullName).HasMaxLength(200).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(u => u.Role).HasMaxLength(20).IsRequired();
        builder.Property(u => u.Region).HasMaxLength(20).IsRequired();
        builder.Property(u => u.CreatedBy).HasMaxLength(256);
        builder.Property(u => u.ModifiedBy).HasMaxLength(256);

        // Domain events are in-memory only; they are written to the outbox table, not to this table.
        builder.Ignore(u => u.DomainEvents);
    }
}
