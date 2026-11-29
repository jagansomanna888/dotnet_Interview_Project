using System.Data.Common;
using System.Net;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ShopFlow.Application.Features;
using ShopFlow.Infrastructure.Persistence;
using Testcontainers.MsSql;

namespace ShopFlow.Api.IntegrationTests.Infrastructure;

// =====================================================================================
//  INTEGRATION TESTS vs UNIT TESTS (Handbook §17.1, §17.3)
//
//  * A UNIT test checks one class in isolation; its dependencies are replaced by fakes (Moq, FakeTimeProvider).
//    It is fast and pinpoints a bug, but it cannot see wiring mistakes: a missing DI registration, a wrong route,
//    a missing [Authorize], a validator that is never called, a SQL query that EF cannot translate.
//  * An INTEGRATION test starts the real application (all layers, real middleware, real DI container, real database)
//    and talks to it over HTTP. It is slower, but it proves that the pieces work TOGETHER.
//
//  WebApplicationFactory<Program> (package Microsoft.AspNetCore.Mvc.Testing) runs the real Program.cs inside the
//  test process on an in-memory TestServer: no TCP port is opened, yet every request goes through the full pipeline
//  (routing, authentication, filters, exception handler). factory.CreateClient() gives an HttpClient wired to it.
//  This works because Program.cs ends with "public partial class Program;" so the test project can name the type.
//
//  Testcontainers (package Testcontainers.MsSql) starts a throw-away SQL Server Docker container from test code
//  and removes it afterwards, so every developer and the CI machine test against the same real database engine.
//
//  HOW TO RUN LOCALLY: Docker must be running (the first run pulls the ~1.5 GB SQL Server image), then
//      dotnet test tests/ShopFlow.Api.IntegrationTests
//  GitHub Actions "ubuntu-latest" runners already have Docker, so the same command works in CI.
// =====================================================================================

/// <summary>
/// The test host: the real ShopFlow API plus a real SQL Server container. One instance is shared by all test classes
/// through the "api" xUnit collection (see <see cref="ApiCollection"/>).
/// </summary>
/// <remarks>
/// WHY A REAL DATABASE AND NOT EF CORE "InMemory"? (Handbook §17.2) The InMemory provider is not a relational
/// database: it ignores unique indexes, foreign keys, transactions and the SQL Server <c>rowversion</c> column, and it
/// cannot run our Dapper reports (hand-written SQL with GROUP BY / window functions). Tests that pass on InMemory can
/// fail in production. Optimistic concurrency (409) and the reports in these tests only work against real SQL Server.
///
/// <c>IAsyncLifetime</c> (xUnit) lets us run async code before the first test (start Docker) and after the last (stop it).
/// </remarks>
public sealed class ShopFlowApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string DatabaseName = "ShopFlowTests";

    // Pinned to the same major version as production-like environments; "2022-latest" is a moving tag within SQL Server 2022.
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    // One login per seeded user for the whole test run (cached tokens). See ApiClientExtensions.
    internal ConcurrentDictionary<SeededUser, Lazy<Task<AuthResponse>>> LoginCache { get; } = new();

    private string _connectionString = string.Empty;

    /// <summary>Starts the container, then builds the host (touching <c>Services</c> triggers it) and seeds the database.</summary>
    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();

        // The container's string points at the "master" database. We want our own database; EnsureCreated makes it.
        var builder = new DbConnectionStringBuilder { ConnectionString = _sqlServer.GetConnectionString() };
        builder["Database"] = DatabaseName;
        _connectionString = builder.ConnectionString;

        // Program.cs only creates/seeds the database when the environment is Development.
        // In "Testing" we do it ourselves: this creates the schema and the seed users/products (see DatabaseInitializer).
        // Reading Services builds the host, which calls ConfigureWebHost below, so the settings are applied first.
        await Services.InitialiseDatabaseAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" disables HTTPS redirection / HSTS in Program.cs (the TestServer speaks plain HTTP).
        builder.UseEnvironment("Testing");

        // UseSetting values are applied as configuration BEFORE Program.cs reads them, and they override appsettings.json
        // (Handbook §11.4: later configuration sources win). Everything else, including the Jwt section that is validated at
        // start-up (ValidateOnStart), still comes from the Api's appsettings.json, which holds valid values.
        builder.UseSetting("ConnectionStrings:Database", _connectionString);
        builder.UseSetting("Outbox:Enabled", "false");     // no background worker: tests stay deterministic
        builder.UseSetting("ConnectionStrings:Redis", ""); // empty = in-memory cache only, no Redis needed

        builder.ConfigureServices(services =>
            // The "auth" rate limit (10 requests/minute per IP) would reject our many logins, because every
            // in-memory request comes from the same (unknown) address. Give each request its own fake IP instead.
            services.AddSingleton<IStartupFilter, UniqueClientIpStartupFilter>());
    }

    // Explicit interface implementation: WebApplicationFactory already has "ValueTask DisposeAsync()" (IAsyncDisposable),
    // xUnit's IAsyncLifetime needs "Task DisposeAsync()". Both cannot be public with the same name.
    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();         // stop the in-memory host first, so nothing uses the database any more
        await _sqlServer.DisposeAsync();   // stops and removes the container
    }

    /// <summary>Middleware that assigns every request a unique remote IP so rate limiting never interferes with tests.</summary>
    private sealed class UniqueClientIpStartupFilter : IStartupFilter
    {
        private static int _counter;

        public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(
            Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
            app =>
            {
                app.Use(nextMiddleware => context =>
                {
                    var n = Interlocked.Increment(ref _counter);
                    context.Connection.RemoteIpAddress = new IPAddress(new byte[] { 10, (byte)(n >> 16), (byte)(n >> 8), (byte)n });
                    return nextMiddleware(context);
                });
                next(app);
            };
    }
}

/// <summary>
/// Declares the xUnit collection "api". Every test class marked <c>[Collection("api")]</c> receives the SAME
/// <see cref="ShopFlowApiFactory"/>, so Docker starts ONE SQL Server (about 20-30 seconds) for all tests instead of one per class.
/// Trade-off: classes in one collection do not run in parallel, and tests share a database, so each test creates its own
/// data (unique SKUs, new users) and never depends on data of another test.
/// </summary>
[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ShopFlowApiFactory>;
