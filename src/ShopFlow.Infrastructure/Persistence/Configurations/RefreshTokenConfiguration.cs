using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Domain.Users;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="RefreshToken"/>. Table: <c>RefreshTokens</c>.</summary>
internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        // 64 random bytes in Base64 = 88 characters. The token is looked up on every refresh call,
        // so it gets a UNIQUE index (fast seek + no duplicates, Handbook §15.1).
        builder.Property(t => t.Token).HasMaxLength(200).IsRequired();
        builder.HasIndex(t => t.Token).IsUnique();

        // Foreign key to Users. "HasOne<User>()" works without a navigation property on RefreshToken
        // (the domain class stays free of EF-specific navigation clutter).
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);   // deleting a user removes their tokens
    }
}
