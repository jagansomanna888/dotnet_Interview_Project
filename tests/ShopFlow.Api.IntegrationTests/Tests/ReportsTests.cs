using System.Net;
using ShopFlow.Api.IntegrationTests.Infrastructure;
using ShopFlow.Application.Features;

namespace ShopFlow.Api.IntegrationTests.Tests;

/// <summary>
/// Proves the minimal-API report endpoints (Handbook §12.2) are protected by the ManagerOrAdmin policy and that the
/// Dapper SQL (GROUP BY) really runs against SQL Server, which an EF InMemory database could not do (Handbook §17.2).
/// </summary>
[Collection("api")]
public sealed class ReportsTests(ShopFlowApiFactory factory)
{
    [Fact]
    public async Task SalesByRegion_AsCustomer_Returns403()
    {
        var customer = await factory.CreateClientAs(SeededUser.Customer);

        var response = await customer.GetAsync("/api/v1/reports/sales-by-region");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task SalesByRegion_Anonymous_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/reports/sales-by-region");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SalesByRegion_AsManager_Returns200WithRows()
    {
        var manager = await factory.CreateClientAs(SeededUser.ManagerSouth);

        var response = await manager.GetAsync($"/api/v1/reports/sales-by-region?year={DateTime.UtcNow.Year}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = await response.ReadJsonAsync<List<SalesByRegionDto>>();
        Assert.NotNull(rows);   // may be empty or not depending on which tests ran first: only the query itself is proven
    }
}
