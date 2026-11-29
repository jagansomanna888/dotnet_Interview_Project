using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Domain.Common;
using ShopFlow.Infrastructure.Persistence;

namespace ShopFlow.Infrastructure.Outbox;

/// <summary>
/// Background worker that publishes the domain events stored in the <c>OutboxMessages</c> table (Handbook §6.11, §18.6).
/// </summary>
/// <remarks>
/// <para><b>Outbox pattern, read side:</b> the write side (<c>DomainEventsToOutboxInterceptor</c>) stores events in the same transaction
/// as the business change. This worker polls the table, deserializes each event and hands it to
/// <see cref="IDomainEventDispatcher"/> (which calls all handlers: send e-mail, push SignalR message …).</para>
/// <para><b>At-least-once delivery / idempotency (Handbook §18.6, §20.4):</b> if the process crashes AFTER a handler ran but BEFORE
/// <c>ProcessedOnUtc</c> is saved, the same event is delivered again after restart. Therefore every event handler must be
/// IDEMPOTENT (running it twice has the same effect as once), e.g. by checking "was this e-mail already sent for this order?".
/// Exactly-once delivery does not exist in distributed systems; at-least-once + idempotent consumers is the practical answer.</para>
/// <para><b>Retries:</b> a failing message gets <c>AttemptCount + 1</c> and the error text; after 5 attempts it is skipped
/// ("poison message") so one bad row cannot block the queue forever. An operator can inspect it (and reset the count).</para>
/// <para><b>Why IServiceScopeFactory? (captive dependency, Handbook §6.11, §11.3):</b> a <see cref="BackgroundService"/> is a SINGLETON
/// living as long as the app. <c>AppDbContext</c> and the event handlers are SCOPED. Injecting them into the constructor would
/// keep ONE DbContext forever (it would grow, and is not thread-safe). Instead we create a NEW scope per batch.</para>
/// </remarks>
public sealed class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        logger.LogInformation("Outbox processor started (every {Seconds}s, batch {Batch})",
            settings.PollingIntervalSeconds, settings.BatchSize);

        // PeriodicTimer (Handbook §6.1): awaitable timer that never overlaps ticks. If a batch takes longer than the
        // interval, the next tick simply waits – no two batches run at the same time. Passing TimeProvider makes it testable.
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.PollingIntervalSeconds), timeProvider);

        try
        {
            do
            {
                try
                {
                    await ProcessBatchAsync(settings.BatchSize, stoppingToken);
                }
                // Exception filter (Handbook §8.4): shutdown cancellation is not an error; any other exception
                // is logged and the loop continues. An unhandled exception here would stop the whole host (.NET 6+).
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Outbox batch failed; will retry on the next tick");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown (Handbook §6.8): the host cancelled stoppingToken.
        }

        logger.LogInformation("Outbox processor stopped");
    }

    private async Task ProcessBatchAsync(int batchSize, CancellationToken cancellationToken)
    {
        // NEW SCOPE PER BATCH → fresh DbContext (small change tracker, no stale data).
        await using var batchScope = scopeFactory.CreateAsyncScope();
        var db = batchScope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Oldest first keeps the event order roughly as it happened. Uses the index (ProcessedOnUtc, OccurredOnUtc).
        var messages = await db.OutboxMessages
            .Where(m => m.ProcessedOnUtc == null && m.AttemptCount < MaxAttempts)
            .OrderBy(m => m.OccurredOnUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0) return;

        logger.LogDebug("Outbox: processing {Count} message(s)", messages.Count);

        foreach (var message in messages)
        {
            try
            {
                var domainEvent = Deserialize(message.Type, message.Content);

                // A SEPARATE scope per message for the HANDLERS: they get their own DbContext. If a handler fails halfway,
                // its half-finished tracked changes are thrown away with its scope and can never be saved together with
                // our "ProcessedOnUtc" bookkeeping (which lives in the batch scope's context).
                await using (var handlerScope = scopeFactory.CreateAsyncScope())
                {
                    var dispatcher = handlerScope.ServiceProvider.GetRequiredService<IDomainEventDispatcher>();
                    await dispatcher.DispatchAsync(domainEvent, cancellationToken);
                }

                message.ProcessedOnUtc = timeProvider.GetUtcNow();
                message.Error = null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                message.AttemptCount++;
                message.Error = Truncate(ex.ToString(), 2000);
                logger.LogWarning(ex, "Outbox message {MessageId} ({Type}) failed, attempt {Attempt}/{Max}",
                    message.Id, message.Type, message.AttemptCount, MaxAttempts);
            }

            // Save after EACH message: the window in which "handler ran but not marked processed" is as small as possible
            // (a crash in that window means redelivery → handlers must be idempotent).
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static IDomainEvent Deserialize(string typeName, string content)
    {
        // The Type column holds Type.FullName of an event defined in the Domain assembly, so we look it up there.
        // We never load arbitrary type names from the database outside this assembly (deserialization-attack hygiene, Handbook §13.5).
        var type = typeof(IDomainEvent).Assembly.GetType(typeName)
                   ?? throw new InvalidOperationException($"Unknown domain event type '{typeName}'.");

        return JsonSerializer.Deserialize(content, type) as IDomainEvent
               ?? throw new InvalidOperationException($"Could not deserialize outbox content as '{typeName}'.");
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
}
