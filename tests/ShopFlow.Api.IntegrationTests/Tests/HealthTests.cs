using System.Net;
using ShopFlow.Api.IntegrationTests.Infrastructure;

namespace ShopFlow.Api.IntegrationTests.Tests;

/// <summary>
/// Proves the two health endpoints behave like Kubernetes/Azure probes expect (Handbook §19.6):
/// "live" answers without touching dependencies, "ready" answers 200 only when the real SQL Server container is reachable.
/// </summary>
[Collection("api")]
public sealed class HealthTests(ShopFlowApiFactory factory)
{
    [Fact]
    public async Task GetLive_ProcessRunning_Returns200()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetReady_DatabaseReachable_Returns200()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        // The "ready" check runs AppDbContext.CanConnectAsync against the Testcontainers database.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
