using System.Diagnostics;

namespace ShopFlow.Api.Middleware;

/// <summary>
/// Measures how long each request takes and logs path, status code and milliseconds (Handbook §16.3 measuring, §11.7 logging).
/// </summary>
/// <remarks>
/// Use vs Run vs Map (Handbook §11.2):
/// <list type="bullet">
/// <item><c>app.Use(...)</c> – middleware that calls <c>next</c>, so the pipeline continues (this class).</item>
/// <item><c>app.Run(...)</c> – terminal middleware: never calls next, ends the pipeline.</item>
/// <item><c>app.Map("/path", ...)</c> – branches the pipeline for a path prefix.</item>
/// </list>
/// Primary constructor (C# 12, Handbook §9.5) captures <c>next</c> and <c>logger</c> as private fields.
/// </remarks>
public sealed class RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            // finally: also log requests that ended with an exception (Handbook §8.1).
            var elapsed = Stopwatch.GetElapsedTime(started);
            var level = elapsed.TotalMilliseconds > 500 ? LogLevel.Warning : LogLevel.Information;

            // Structured logging: {Path} etc. become searchable properties, not just text (Handbook §11.7).
            logger.Log(level, "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                context.Request.Method, context.Request.Path.Value, context.Response.StatusCode, elapsed.TotalMilliseconds);
        }
    }
}
