using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ShopFlow.Application.Common.Exceptions;
using ShopFlow.Domain.Exceptions;

namespace ShopFlow.Api.ErrorHandling;

/// <summary>
/// ONE place that turns unexpected exceptions into HTTP responses with <c>ProblemDetails</c> (RFC 9457) JSON.
/// Controllers contain no try/catch (Handbook §12.8, §8.5).
/// </summary>
/// <remarks>
/// <see cref="IExceptionHandler"/> (since .NET 8) is called by <c>UseExceptionHandler()</c>. Returning true means
/// "handled, stop"; false lets the next handler (or the default behaviour) run.
/// Expected business failures do NOT come here: they travel as <c>Result</c> values (see ResultExtensions).
/// </remarks>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client disconnected: nobody is listening, so this is not an error (Handbook §6.8).
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Request was cancelled by the client.");
            httpContext.Response.StatusCode = 499; // non-standard "client closed request"
            return true;
        }

        // Switch expression with type patterns (Handbook §9.2). The first matching arm wins.
        ProblemDetails problem = exception switch
        {
            ValidationException ex => new ValidationProblemDetails(ex.Errors.ToDictionary(e => e.Key, e => e.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation failed",
                Detail = "One or more validation errors occurred."
            },
            NotFoundException ex => Create(StatusCodes.Status404NotFound, "Resource not found", ex.Message),
            BusinessRuleException ex => Create(StatusCodes.Status422UnprocessableEntity, "Business rule violated", ex.Message),
            ConcurrencyConflictException => Create(StatusCodes.Status409Conflict, "Concurrency conflict",
                "The record was changed by someone else. Reload it and try again."),

            // Anything else is a bug or an outage. The client gets NO exception message, stack trace or SQL:
            // that would be "sensitive data exposure" (Handbook §13.5). The details go to the log instead.
            _ => Create(StatusCodes.Status500InternalServerError, "An unexpected error occurred",
                "Something went wrong on our side. Please quote the traceId when contacting support.")
        };

        // 5xx = our fault -> Error with stack trace. 4xx = caller's fault -> Warning only (Handbook §11.7 log levels).
        if (problem.Status >= 500)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        else
            logger.LogWarning("Request failed with {Status} {ExceptionType}: {Message}",
                problem.Status, exception.GetType().Name, exception.Message);

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;

        // IProblemDetailsService runs CustomizeProblemDetails (adds traceId + correlationId) and honours content negotiation.
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails Create(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}
