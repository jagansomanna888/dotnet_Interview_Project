using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopFlow.Infrastructure.Persistence.Outbox;

namespace ShopFlow.Infrastructure.Persistence.Configurations;

/// <summary>Table mapping of <see cref="OutboxMessage"/>. Table: <c>OutboxMessages</c>.</summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.Type).HasMaxLength(500).IsRequired();
        builder.Property(m => m.Content).IsRequired();   // no max length → nvarchar(max) for the JSON
        builder.Property(m => m.Error).HasMaxLength(2000);

        // The worker runs "WHERE ProcessedOnUtc IS NULL ORDER BY OccurredOnUtc" every few seconds.
        // This index keeps that query fast even when millions of processed rows pile up (Handbook §15.1, §15.6).
        builder.HasIndex(m => new { m.ProcessedOnUtc, m.OccurredOnUtc });
    }
}
