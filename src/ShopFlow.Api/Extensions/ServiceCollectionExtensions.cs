using ShopFlow.Domain.Users;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShopFlow.Api.Authorization;
using ShopFlow.Api.ErrorHandling;
using ShopFlow.Api.Filters;
using ShopFlow.Api.Middleware;
using ShopFlow.Api.Realtime;
using ShopFlow.Api.Services;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Infrastructure.Persistence;

namespace ShopFlow.Api.Extensions;

/// <summary>
/// Registers everything the Api layer needs in the DI container. Keeping this out of Program.cs keeps Program.cs
/// readable: an extension method per layer is the standard composition-root style (Handbook §11.1, §5.4).
/// </summary>
public static class ServiceCollectionExtensions
{
    public const string FrontendCorsPolicy = "Frontend";
    public const string ApiRateLimitPolicy = "api";
    public const string AuthRateLimitPolicy = "auth";
    public const string ReportsCachePolicy = "reports";
    public const string ReadyHealthTag = "ready";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        // ------------------------------------------------------------------ Controllers + JSON (Handbook §12.2)
        services.AddControllers()
            .AddJsonOptions(o =>
                // Enums travel as "Pending" instead of 0, which is readable and safe when enum order changes.
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Minimal APIs use their own JSON options object, so configure both.
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // ------------------------------------------------------------------ Error handling (Handbook §12.8)
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = ctx =>
            {
                // Every ProblemDetails body (also 401/404 produced by the framework) gets both ids,
                // so a user can quote them and we can find the logs (Handbook §18.7).
                ctx.ProblemDetails.Extensions["traceId"] =
                    ctx.HttpContext.Features.Get<IHttpActivityFeature>()?.Activity.TraceId.ToString() ?? ctx.HttpContext.TraceIdentifier;
                ctx.ProblemDetails.Extensions["correlationId"] =
                    ctx.HttpContext.Items[CorrelationIdMiddleware.ItemKey] as string;
            });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // ------------------------------------------------------------------ Dependency injection (Handbook §11.3)
        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);   // time is injected, never DateTime.Now (Handbook §17.2)
        services.AddScoped<ICurrentUser, CurrentUser>(); // scoped: one per request, reads that request's claims

        // Singleton is safe: IHubContext is a singleton and this class holds no per-request state.
        services.AddSingleton<IOrderNotifier, SignalROrderNotifier>();
        services.AddSignalR();

        // Audit filter: registered so [ServiceFilter] can resolve it (see OrdersController).
        // ServiceFilter vs TypeFilter: ServiceFilter takes the filter FROM the container (we control the lifetime,
        // here scoped), TypeFilter creates a new instance per use and only injects its dependencies.
        // ServiceFilter is chosen because the filter is a normal DI service and easy to replace in tests. Handbook §12.6
        services.AddScoped<AuditActionFilter>();

        // ------------------------------------------------------------------ API versioning (Handbook §12.9)
        services.AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1, 0);
                o.AssumeDefaultVersionWhenUnspecified = true;       // old clients without a version keep working
                o.ReportApiVersions = true;                         // adds api-supported-versions response header
                o.ApiVersionReader = new UrlSegmentApiVersionReader(); // /api/v1/...
            })
            .AddMvc()
            .AddApiExplorer(o =>
            {
                o.GroupNameFormat = "'v'VVV";
                o.SubstituteApiVersionInUrl = true; // OpenAPI shows /api/v1/products, not /api/v{version}/products
            });

        // ------------------------------------------------------------------ OpenAPI (Handbook §12.11)
        // Built-in .NET 9+ generator; the document is served at /openapi/v1.json. Swagger UI (Swashbuckle) only renders it.
        services.AddOpenApi();

        // ------------------------------------------------------------------ Authorization (Handbook §13.3)
        // Authentication (JWT) is registered by AddInfrastructure. Policies are an Api concern.
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Policies.ManagerOrAdmin, p => p.RequireRole(Roles.Manager, Roles.Admin))
            .AddPolicy(Policies.CustomerOnly, p => p.RequireRole(Roles.Customer))
            // Resource-based policy: only evaluated when a resource is passed to IAuthorizationService.
            .AddPolicy(Policies.SameRegion, p => p.AddRequirements(new SameRegionRequirement()));

        // Handlers are found through IEnumerable<IAuthorizationHandler>, hence this registration (Handbook §11.3).
        services.AddSingleton<IAuthorizationHandler, SameRegionAuthorizationHandler>();

        // SignalR in browsers cannot send an Authorization header over WebSockets, so the token comes in
        // the query string (?access_token=...). We add that to the JwtBearer setup done in Infrastructure.
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.Events ??= new JwtBearerEvents();
            var existing = options.Events.OnMessageReceived;
            options.Events.OnMessageReceived = async context =>
            {
                if (existing is not null) await existing(context);

                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = token;
                }
            };
        });

        // ------------------------------------------------------------------ CORS (Handbook §13.4)
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
            .WithOrigins(origins)        // an explicit list: never AllowAnyOrigin together with credentials
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));       // required by SignalR (cookies / negotiate)

        // ------------------------------------------------------------------ Rate limiting (Handbook §12.11)
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // "api": 100 requests/minute per logged-in user, or per IP address for anonymous callers.
            options.AddPolicy(ApiRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.User.FindFirst(ShopFlowClaims.UserId)?.Value
                                  ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0 // reject immediately instead of queueing
                    }));

            // "auth": stricter, per IP, to slow down password guessing (brute force, Handbook §13.5).
            options.AddPolicy(AuthRateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            // Tell well-behaved clients when to retry.
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    title = "Too many requests",
                    status = StatusCodes.Status429TooManyRequests,
                    detail = "Rate limit exceeded. Try again later."
                }, cancellationToken);
            };
        });

        // ------------------------------------------------------------------ Output cache (Handbook §16.1)
        services.AddOutputCache(options => options.AddPolicy(ReportsCachePolicy, ReportsOutputCachePolicy.Instance));

        // ------------------------------------------------------------------ Health checks (Handbook §19.6)
        // "live" = the process runs (no checks). "ready" = dependencies work (database), used by Kubernetes/Azure probes.
        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(tags: [ReadyHealthTag]);

        return services;
    }
}
