using Microsoft.Extensions.Logging;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Behaviors;

/// <summary>
/// Pipeline behaviour #1 (outermost): logs the start, the end and failures of every request
/// (Decorator / Chain of Responsibility, Handbook §3.6, §3.7, §18.3).
/// </summary>
/// <remarks>
/// Written ONCE, applies to ALL handlers: that is the benefit of a pipeline (cross-cutting concerns, Handbook §18.3).
/// Registered as an open generic, so the DI container creates <c>LoggingBehavior&lt;PlaceOrderCommand, Result&lt;...&gt;&gt;</c> on demand.
/// </remarks>
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> HandleAsync(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;

        // BeginScope: every log line written inside (also by the handler!) automatically carries "RequestName"
        // as structured data, so you can filter all logs of one use case in Seq / App Insights (Handbook §11.7, §18.7).
        using (logger.BeginScope(new Dictionary<string, object> { ["RequestName"] = requestName }))
        {
            // Message TEMPLATE with a named placeholder, NOT string interpolation: the value is stored as a
            // searchable property and the template can be cached (structured logging, Handbook §11.7).
            // We never log the request body: it can hold passwords or card data (Handbook §13.5 data exposure).
            logger.LogInformation("Handling {RequestName}", requestName);

            try
            {
                var response = await next();

                // Result pattern: an expected failure is not an exception, so we log it here ourselves (Handbook §8.5).
                if (response is Result { IsFailure: true } failed)
                    logger.LogWarning("{RequestName} failed with {ErrorCode} ({ErrorType}): {ErrorMessage}",
                        requestName, failed.Error.Code, failed.Error.Type, failed.Error.Message);
                else
                    logger.LogInformation("Handled {RequestName}", requestName);

                return response;
            }
            catch (Exception ex)
            {
                // Log, then "throw;" (NOT "throw ex;") so the original stack trace is kept (Handbook §8.2).
                logger.LogError(ex, "{RequestName} threw {ExceptionType}", requestName, ex.GetType().Name);
                throw;
            }
        }
    }
}
