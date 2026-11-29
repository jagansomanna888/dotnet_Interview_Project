using System.Diagnostics;

namespace ShopFlow.Api.Middleware;

/// <summary>
/// Gives every request a correlation id: reuse the caller's <c>X-Correlation-Id</c> header or create a new one.
/// The id is (1) returned in the response header, (2) stored in <c>HttpContext.Items</c> for ProblemDetails,
/// and (3) pushed into a logger scope so EVERY log line of the request contains it (Handbook §18.7, §11.7).
/// </summary>
/// <remarks>
/// Convention-based middleware: a constructor taking <see cref="RequestDelegate"/> and an <c>InvokeAsync</c> method.
/// It is created once (singleton-like), so scoped services must be taken as <c>InvokeAsync</c> parameters, not in the constructor (Handbook §11.3).
/// </remarks>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        // Accept the caller's id (so a chain of services shares one id), otherwise use the trace id or a new Guid.
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 100)
        {
            correlationId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        }

        context.Items[ItemKey] = correlationId;

        // OnStarting runs just before the response headers are sent. We use it instead of setting the header now,
        // because the exception handler middleware CLEARS response headers when it handles an error.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // BeginScope: every log written inside this using block (by any class) carries these properties (Handbook §11.7).
        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["TraceId"] = context.TraceIdentifier
        }))
        {
            await next(context);
        }
    }
}
