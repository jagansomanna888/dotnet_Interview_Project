namespace ShopFlow.Infrastructure.Persistence.Outbox;

/// <summary>
/// One row of the OUTBOX table: a domain event that was saved in the same database transaction as the
/// business change, and that a background worker publishes later (Outbox pattern, Handbook §18.6).
/// </summary>
/// <remarks>
/// Why not publish the event directly after <c>SaveChanges</c>? Because the app could crash between the two steps:
/// the order is saved but nobody is told (or the other way round). With an outbox, "order saved" and
/// "event stored" are ONE atomic commit, and the worker retries until the event is delivered
/// (at-least-once delivery → handlers must be idempotent, Handbook §18.6, §20.4).
/// </remarks>
public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>CLR type name of the event (<c>Type.FullName</c>), used to deserialize <see cref="Content"/>.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>The event as JSON (System.Text.Json).</summary>
    public string Content { get; set; } = string.Empty;

    public DateTimeOffset OccurredOnUtc { get; set; }

    /// <summary>Null = not published yet. The worker sets it after the handlers ran.</summary>
    public DateTimeOffset? ProcessedOnUtc { get; set; }

    /// <summary>Last failure message, for troubleshooting.</summary>
    public string? Error { get; set; }

    /// <summary>How many times publishing failed. After 5 the worker stops trying (a "poison" message).</summary>
    public int AttemptCount { get; set; }
}
