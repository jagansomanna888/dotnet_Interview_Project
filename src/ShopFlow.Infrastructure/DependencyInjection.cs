using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Queries;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Infrastructure.Authentication;
using ShopFlow.Infrastructure.Caching;
using ShopFlow.Infrastructure.Notifications;
using ShopFlow.Infrastructure.ExternalApis;
using ShopFlow.Infrastructure.Outbox;
using ShopFlow.Infrastructure.Payments;
using ShopFlow.Infrastructure.Persistence;
using ShopFlow.Infrastructure.Persistence.Interceptors;
using ShopFlow.Infrastructure.Persistence.Queries;
using ShopFlow.Infrastructure.Persistence.Repositories;

namespace ShopFlow.Infrastructure;

/// <summary>
/// The Infrastructure layer's entry in the composition root: <c>builder.Services.AddInfrastructure(config, env)</c>
/// (Handbook §11.1, §18.1). This is the ONLY place that knows which class implements which Application interface.
/// </summary>
/// <remarks>
/// Lifetime cheat sheet used below (Handbook §11.3):
/// <list type="bullet">
/// <item><b>Singleton</b> – one instance for the whole app: stateless or thread-safe things (clock, hashers, cache, connection factory).</item>
/// <item><b>Scoped</b> – one instance per HTTP request (or per manual scope): anything using the DbContext.</item>
/// <item><b>Transient</b> – a new instance every time: lightweight, stateless helpers (typed HttpClients).</item>
/// <item>Captive dependency rule: a service may only depend on services with an EQUAL OR LONGER lifetime.</item>
/// </list>
/// </remarks>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:Database' is missing.");

        // ------------------------------------------------------------------ clock
        // TryAdd = "register only if nobody did yet", so tests can register a FakeTimeProvider first (Handbook §17.2).
        // Singleton: the system clock has no state.
        services.TryAddSingleton(TimeProvider.System);

        // ------------------------------------------------------------------ database (EF Core)
        // Fallback "nobody" user so interceptors can be built outside the API. The API's own registration replaces it.
        services.TryAddScoped<ICurrentUser, SystemCurrentUser>();

        // Interceptors are SCOPED because AuditableEntityInterceptor needs the scoped ICurrentUser.
        // REGISTRATION ORDER = EXECUTION ORDER: soft delete first (Deleted → Modified), then audit (sets ModifiedAt),
        // then the outbox (collects events).
        services.AddScoped<ISaveChangesInterceptor, SoftDeleteInterceptor>();
        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddScoped<ISaveChangesInterceptor, DomainEventsToOutboxInterceptor>();

        // AddDbContext = SCOPED by default: one DbContext per request, never shared between threads (Handbook §14.1, §11.3).
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
                // Retry on transient SQL errors (timeouts, Azure SQL failovers) up to 3 times with back-off (Handbook §14.6, §16.2).
                // Consequence: manual transactions must go through CreateExecutionStrategy (see UnitOfWork).
                sql.EnableRetryOnFailure(maxRetryCount: 3));

            // Hand the registered interceptors to EF Core (Handbook §14.9).
            options.AddInterceptors(serviceProvider.GetServices<ISaveChangesInterceptor>());

            // Sensitive data logging prints parameter VALUES (emails, ids) into logs → only on a developer machine (Handbook §13.6).
            if (environment.IsDevelopment())
            {
                options.EnableSensitiveDataLogging();
                options.EnableDetailedErrors();
            }
        });

        // ------------------------------------------------------------------ write side: repositories + unit of work
        // Scoped: they all must share the SAME DbContext inside one request, so that "Add" in a repository
        // and "SaveChanges" in the unit of work talk to the same change tracker (Handbook §3.5).
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // ------------------------------------------------------------------ read side (CQRS queries)
        services.AddScoped<IProductQueries, ProductQueries>();     // scoped: EF Core DbContext
        services.AddScoped<IOrderQueries, OrderQueries>();        // scoped: EF Core DbContext
        // Singleton: only holds the connection string; connections are created (and pooled by ADO.NET) per call.
        services.AddSingleton<IDbConnectionFactory>(_ => new SqlConnectionFactory(connectionString));
        services.AddScoped<IReportQueries, ReportQueries>();      // scoped for consistency; it opens its own connection

        // ------------------------------------------------------------------ authentication
        // Options pattern (Handbook §11.5): bind section → validate DataAnnotations → ValidateOnStart = fail at startup.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Singleton: stateless and thread-safe (the hasher and the token handler have no per-request data).
        services.AddSingleton<IPasswordHasher, PasswordHasherService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddJwtAuthentication();   // AddAuthentication + AddJwtBearer(...) configured from JwtOptions

        // ------------------------------------------------------------------ caching (HybridCache = L1 memory + optional L2 Redis)
        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            // Registering IDistributedCache with Redis is all that is needed: HybridCache finds it and uses it as L2 (Handbook §16.1).
            services.AddStackExchangeRedisCache(redis =>
            {
                redis.Configuration = redisConnection;
                redis.InstanceName = "shopflow:";   // key prefix, so several apps can share one Redis
            });
        }

        services.AddHybridCache(hybrid =>
        {
            hybrid.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),             // how long in L2 (Redis)
                LocalCacheExpiration = TimeSpan.FromMinutes(1)    // how long in L1 (this process)
            };
        });
        services.AddSingleton<ICacheService, HybridCacheService>();   // singleton: HybridCache is thread-safe

        // ------------------------------------------------------------------ e-mail
        // Singleton: only a logger. Swap for an SMTP/SendGrid sender in production by changing this line.
        services.AddSingleton<IEmailSender, LoggingEmailSender>();

        // ------------------------------------------------------------------ payments (keyed services, Handbook §3.4)
        // Same interface, different KEY → resolve with GetKeyedService<IPaymentGateway>("fakepay").
        // Scoped: a real gateway would hold per-request state such as a correlation id or a scoped HttpClient.
        services.AddKeyedScoped<IPaymentGateway, FakePaymentGateway>(FakePaymentGateway.ProviderName);
        services.AddKeyedScoped<IPaymentGateway, SimulatedCardGateway>(SimulatedCardGateway.ProviderName);
        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();   // scoped: resolves scoped gateways

        // ------------------------------------------------------------------ external API (typed HttpClient + resilience)
        var exchangeBaseUrl = configuration["ExternalApis:ExchangeRates:BaseUrl"];
        if (string.IsNullOrWhiteSpace(exchangeBaseUrl)) exchangeBaseUrl = "https://api.frankfurter.app/";
        if (!exchangeBaseUrl.EndsWith('/')) exchangeBaseUrl += "/";   // BaseAddress needs the trailing slash for relative URLs

        // AddHttpClient<TInterface, TImplementation>: IHttpClientFactory manages and recycles the HttpMessageHandler,
        // the client class is TRANSIENT (Handbook §7.5, §11.3). Never create HttpClient with "new" per request.
        services.AddHttpClient<IExchangeRateClient, ExchangeRateClient>(client =>
            {
                client.BaseAddress = new Uri(exchangeBaseUrl);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            // Microsoft.Extensions.Http.Resilience (Polly v8): rate limiter + total timeout + retry + circuit breaker + attempt timeout
            // with sensible defaults (Handbook §16.2, §20.7).
            .AddStandardResilienceHandler();

        // ------------------------------------------------------------------ outbox background worker (Handbook §6.11, §18.6)
        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection(OutboxOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Enabled defaults to true when the key is absent: "!= false" treats null (missing) as enabled.
        // AddHostedService registers a SINGLETON; the worker creates scopes itself (no captive dependency).
        if (configuration.GetValue<bool?>($"{OutboxOptions.SectionName}:Enabled") != false)
            services.AddHostedService<OutboxProcessor>();

        return services;
    }
}
