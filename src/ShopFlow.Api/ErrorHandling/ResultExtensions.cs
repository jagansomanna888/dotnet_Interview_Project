using Microsoft.AspNetCore.Mvc;
using ShopFlow.Domain.Common;

namespace ShopFlow.Api.ErrorHandling;

/// <summary>
/// Converts the Domain <see cref="Result"/> pattern into HTTP responses (Handbook §8.5, §12.7).
/// The Domain/Application layers know nothing about HTTP; this Api-layer class is the only translator.
/// Extension methods (Handbook §5.4) keep controller actions to one line.
/// </summary>
public static class ResultExtensions
{
    /// <summary>Error.Type to HTTP status code (the table agreed in the shared brief).</summary>
    public static int ToStatusCode(this ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError
    };

    // ------------------------------------------------------------------ MVC controllers

    /// <summary>Failure to ProblemDetails with title = error code, detail = message.</summary>
    public static ActionResult ToProblem(this Error error, ControllerBase controller)
    {
        // ControllerBase.Problem uses ProblemDetailsFactory, which also adds traceId automatically.
        var result = (ObjectResult)controller.Problem(detail: error.Message, statusCode: error.Type.ToStatusCode(), title: error.Code);

        // Controllers declare [Produces("application/json")], which would otherwise override the content type.
        // RFC 9457 says error bodies are "application/problem+json", so clients can detect them reliably.
        result.ContentTypes.Clear();
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    /// <summary>Success becomes 204 No Content, failure becomes ProblemDetails.</summary>
    public static ActionResult ToActionResult(this Result result, ControllerBase controller) =>
        result.IsSuccess ? controller.NoContent() : result.Error.ToProblem(controller);

    /// <summary>Success becomes 200 OK with the value, failure becomes ProblemDetails.</summary>
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, ControllerBase controller) =>
        result.IsSuccess ? controller.Ok(result.Value) : result.Error.ToProblem(controller);

    /// <summary>Same, but the caller chooses the success response (e.g. 201 Created) with a lambda (Handbook §5.1).</summary>
    public static ActionResult<T> ToActionResult<T>(this Result<T> result, ControllerBase controller, Func<T, ActionResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem(controller);

    // ------------------------------------------------------------------ Minimal APIs

    /// <summary>Failure to an <see cref="IResult"/> ProblemDetails for minimal API endpoints (Handbook §12.2).</summary>
    public static IResult ToProblemResult(this Error error) =>
        TypedResults.Problem(detail: error.Message, statusCode: error.Type.ToStatusCode(), title: error.Code);

    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblemResult();

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblemResult();
}
