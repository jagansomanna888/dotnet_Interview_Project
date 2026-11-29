using ShopFlow.Api.Authorization;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Extensions;
using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Features.Reports;

namespace ShopFlow.Api.Endpoints;

/// <summary>
/// Reporting endpoints written as MINIMAL APIs (Handbook §12.2): no controller class, just lambdas mapped to routes.
/// Less ceremony and faster start-up than MVC; MVC offers filters and model-binding extras. Both live side by side here.
/// </summary>
public static class ReportEndpoints
{
    /// <summary>Query-string parameters bound with [AsParameters] (Handbook §12.4): one object instead of many lambda arguments.</summary>
    public sealed record YearParameters(ISender Sender, TimeProvider Clock, CancellationToken CancellationToken, int? Year = null);

    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        // MapGroup: shared prefix + shared metadata for all endpoints inside it.
        var group = app.MapGroup("/api/v1/reports")
            .RequireAuthorization(Policies.ManagerOrAdmin)
            .RequireRateLimiting(ServiceCollectionExtensions.ApiRateLimitPolicy)
            .WithTags("Reports");

        group.MapGet("/sales-by-region", GetSalesByRegion)
            .WithSummary("Orders and revenue per region for a year (GROUP BY).")
            .CacheOutput(ServiceCollectionExtensions.ReportsCachePolicy);

        group.MapGet("/top-customers", GetTopCustomers)
            .WithSummary("Top customers by spend using DENSE_RANK().")
            .CacheOutput(ServiceCollectionExtensions.ReportsCachePolicy);

        group.MapGet("/monthly-revenue", GetMonthlyRevenue)
            .WithSummary("Revenue per month with a running total (window function).")
            .CacheOutput(ServiceCollectionExtensions.ReportsCachePolicy);

        return app;
    }

    // Return type Results<Ok<T>, ProblemHttpResult>-style unions would be even more explicit; we return IResult
    // because ResultExtensions.ToHttpResult picks the status from the Error (Handbook §12.7).
    private static async Task<IResult> GetSalesByRegion([AsParameters] YearParameters p)
    {
        var year = p.Year ?? p.Clock.GetUtcNow().Year;
        var result = await p.Sender.SendAsync(new GetSalesByRegionQuery(year), p.CancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GetMonthlyRevenue([AsParameters] YearParameters p)
    {
        var year = p.Year ?? p.Clock.GetUtcNow().Year;
        var result = await p.Sender.SendAsync(new GetMonthlyRevenueQuery(year), p.CancellationToken);
        return result.ToHttpResult();
    }

    // Simple query parameter: /top-customers?top=5. Services (ISender) are injected by type, no attribute needed.
    private static async Task<IResult> GetTopCustomers(ISender sender, CancellationToken cancellationToken, int top = 10)
    {
        // Guard against absurd values from the query string.
        var result = await sender.SendAsync(new GetTopCustomersQuery(Math.Clamp(top, 1, 100)), cancellationToken);
        return result.ToHttpResult();
    }
}
