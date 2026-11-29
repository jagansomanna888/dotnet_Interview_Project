using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Messaging;

namespace ShopFlow.Application.Behaviors;

/// <summary>
/// Pipeline behaviour #3 (innermost, closest to the handler): measures how long the handler takes and logs a
/// warning when it is slow (Handbook §16.3, §20.1 "slow API").
/// </summary>
/// <remarks>
/// It is registered AFTER validation, so the time of rejected requests is not counted.
/// <see cref="TimeProvider.GetTimestamp"/> + <see cref="TimeProvider.GetElapsedTime(long, long)"/> is the testable
/// version of <c>Stopwatch</c> and allocates nothing (Handbook §17.2).
/// </remarks>
internal sealed class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger,
    TimeProvider timeProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // const = compile-time value (Handbook §1.5).
    private const int SlowThresholdMilliseconds = 500;

    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var startTimestamp = timeProvider.GetTimestamp();

        try
        {
            return await next();
        }
        finally
        {
            // finally: we also measure requests that threw an exception (Handbook §8.1).
            var elapsed = timeProvider.GetElapsedTime(startTimestamp);
            if (elapsed.TotalMilliseconds > SlowThresholdMilliseconds)
            {
                logger.LogWarning("Slow request {RequestName} took {ElapsedMilliseconds} ms (threshold {ThresholdMilliseconds} ms)",
                    typeof(TRequest).Name, (long)elapsed.TotalMilliseconds, SlowThresholdMilliseconds);
            }
        }
    }
}
