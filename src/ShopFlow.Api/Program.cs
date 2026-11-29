using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using ShopFlow.Api.Endpoints;
using ShopFlow.Api.Extensions;
using ShopFlow.Api.Middleware;
using ShopFlow.Api.Realtime;
using ShopFlow.Application;
using ShopFlow.Infrastructure;
using ShopFlow.Infrastructure.Persistence;

// Top-level statements (Handbook §9.7): the compiler wraps this file in a hidden Main method.
// Program.cs is the "composition root" of the application (Handbook §11.1): the one place that knows every layer.
//
// WebApplication.CreateBuilder loads configuration in this order, later sources win (Handbook §11.4):
//   appsettings.json -> appsettings.{Environment}.json -> user-secrets (Development) -> environment variables -> command line.
var builder = WebApplication.CreateBuilder(args);

// =====================================================================================
//  1. SERVICES  – register things in the DI container. Order does NOT matter here,
//     because nothing runs yet; the container is only a list of "how to create X".
// =====================================================================================
builder.Services.AddApplication();                                              // handlers, validators, mediator
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment); // EF Core, JWT auth, repositories...
builder.Services.AddApiServices(builder.Configuration);                         // controllers, policies, CORS, rate limits...

var app = builder.Build();

// =====================================================================================
//  2. MIDDLEWARE PIPELINE  – here ORDER MATTERS (Handbook §11.2).
//     Each request flows DOWN through the list; the response flows back UP in reverse.
//     A middleware can only protect or observe what comes AFTER it. For example:
//       * the exception handler must be early so it can catch exceptions thrown by everything below it;
//       * UseAuthentication must come before UseAuthorization (who are you? before may you?);
//       * UseCors must run before auth so that browser preflight (OPTIONS) requests are answered
//         without credentials (Handbook §13.4);
//       * UseRouting must come before anything that reads endpoint metadata (rate limiter, authorization, output cache).
// =====================================================================================

// Correlation id first: the id must exist for every later log line and also for error responses,
// including the ones written by the exception handler right below.
app.UseMiddleware<CorrelationIdMiddleware>();

// Catches exceptions from all middleware and controllers below and runs GlobalExceptionHandler (Handbook §12.8).
app.UseExceptionHandler();

// Turns bodiless 401/403/404/... responses into ProblemDetails JSON.
app.UseStatusCodePages();

// Environments (Handbook §11.6): ASPNETCORE_ENVIRONMENT = Development / Testing / Staging / Production.
// HSTS + HTTPS redirect only for real deployments. Development and the integration-test host use plain HTTP.
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Timing is registered after the correlation id so its log line carries the id. (Use vs Run vs Map: see the class.)
app.UseMiddleware<RequestTimingMiddleware>();

app.UseRouting();   // explicit, so the next middlewares can see which endpoint was selected

app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);

// Authentication BEFORE the rate limiter so the "api" policy can partition by user id instead of only by IP.
app.UseAuthentication();   // reads the JWT and sets HttpContext.User
app.UseRateLimiter();      // after routing: endpoint-level [EnableRateLimiting] is visible
app.UseAuthorization();    // checks [Authorize] / policies against HttpContext.User
app.UseOutputCache();      // after authorization so a cached report is never served to an unauthorised caller

// ---- Endpoints (the terminal part of the pipeline) ----
// Rate-limit policies are applied with [EnableRateLimiting] on each controller / on the report group.
app.MapControllers();
app.MapReportEndpoints();                                    // minimal APIs (Handbook §12.2)
app.MapHub<OrdersHub>("/hubs/orders");                       // SignalR

// Liveness: "is the process alive?" – runs no checks, so it never fails because of the database.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
// Readiness: "can it serve traffic?" – runs checks tagged "ready" (database). Handbook §19.6
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(ServiceCollectionExtensions.ReadyHealthTag)
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();   // serves /openapi/v1.json
    app.UseSwaggerUI(o =>   // Swagger UI at /swagger renders the built-in OpenAPI document (Handbook §12.11)
    {
        o.SwaggerEndpoint("/openapi/v1.json", "ShopFlow API v1");
        o.RoutePrefix = "swagger";
    });

    // Create/migrate the database and seed demo data (only in Development, never silently in production).
    await app.Services.InitialiseDatabaseAsync();
}

await app.RunAsync();

// Makes the generated Program class public so integration tests can use WebApplicationFactory<Program> (Handbook §17.3).
public partial class Program;
