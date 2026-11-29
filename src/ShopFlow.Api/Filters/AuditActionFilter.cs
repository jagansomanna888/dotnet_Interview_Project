using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using ShopFlow.Application.Abstractions.Services;

namespace ShopFlow.Api.Filters;

/// <summary>
/// Writes an audit log line around an MVC action: who called which action, how many arguments, and the result status.
/// </summary>
/// <remarks>
/// FILTERS vs MIDDLEWARE (Handbook §12.6, §11.2): a filter runs INSIDE MVC, so it knows the action name, the bound
/// arguments and the <c>IActionResult</c>. Middleware sees only raw HTTP. That is why auditing is a filter.
/// Applied with <c>[ServiceFilter(typeof(AuditActionFilter))]</c> so the filter is created by DI and can take
/// <see cref="ICurrentUser"/> in its constructor (see AddApiServices for why not TypeFilter).
/// </remarks>
public sealed class AuditActionFilter(ICurrentUser currentUser, ILogger<AuditActionFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var action = context.ActionDescriptor.DisplayName;
        var userId = currentUser.UserId?.ToString() ?? "anonymous";

        // Only the COUNT of arguments is logged. Logging the values could leak personal data (Handbook §13.5).
        logger.LogInformation("AUDIT start: user {UserId} ({Role}) calls {Action} with {ArgumentCount} argument(s)",
            userId, currentUser.Role, action, context.ActionArguments.Count);

        // Everything after this line runs AFTER the action has executed (the "onion" model).
        var executed = await next();

        var status = executed.Result is IStatusCodeActionResult { StatusCode: { } code }
            ? code
            : executed.HttpContext.Response.StatusCode;

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            logger.LogWarning("AUDIT end: user {UserId} {Action} threw {ExceptionType}", userId, action, executed.Exception.GetType().Name);
        }
        else
        {
            logger.LogInformation("AUDIT end: user {UserId} {Action} finished with status {StatusCode}", userId, action, status);
        }
    }
}
