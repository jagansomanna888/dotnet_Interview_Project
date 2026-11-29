using System.ComponentModel.DataAnnotations;

namespace ShopFlow.Infrastructure.Outbox;

/// <summary>Settings of the "Outbox" configuration section (Options pattern, Handbook §11.5).</summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>Set to false (e.g. in integration tests) to not start the background worker at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Seconds between two polls of the outbox table.</summary>
    [Range(1, 3600)]
    public int PollingIntervalSeconds { get; set; } = 5;

    /// <summary>Maximum number of messages handled per poll.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; set; } = 20;
}
