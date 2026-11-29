using System.Net;
using System.Net.Http.Json;
using ShopFlow.Api.Contracts;
using ShopFlow.Api.IntegrationTests.Infrastructure;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;

namespace ShopFlow.Api.IntegrationTests.Tests;

/// <summary>
/// Proves the product catalogue over HTTP: public reads with paging, 404 as ProblemDetails, role-based protection of
/// writes (401 anonymous, 403 customer, 201 admin), optimistic concurrency (409 for a stale RowVersion, Handbook §14.7)
/// and API versioning (v2 adds <c>inStock</c>, Handbook §12.9).
/// </summary>
[Collection("api")]
public sealed class ProductsTests(ShopFlowApiFactory factory)
{
    [Fact]
    public async Task List_Anonymous_Returns200WithPagingFields()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/products?page=1&pageSize=5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadJsonAsync<PagedResult<ProductDto>>();
        Assert.Equal(1, page.Page);
        Assert.Equal(5, page.PageSize);
        Assert.True(page.TotalCount >= 8);          // the 8 seeded products at least
        Assert.Equal(5, page.Items.Count);
    }

    [Fact]
    public async Task GetById_UnknownId_Returns404ProblemDetails()
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/products/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync<ProblemBody>();
        Assert.Equal(404, problem.Status);
    }

    [Fact]
    public async Task Create_AsCustomer_Returns403()
    {
        var customer = await factory.CreateClientAs(SeededUser.Customer);

        var response = await customer.PostAsJsonAsync("/api/v1/products", NewProductBody(), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_Anonymous_Returns401()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/products", NewProductBody(), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsAdmin_Returns201WithLocationHeader()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);

        var response = await admin.PostAsJsonAsync("/api/v1/products", NewProductBody(), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = await response.ReadJsonAsync<Guid>();
        Assert.NotNull(response.Headers.Location);
        Assert.Contains(id.ToString(), response.Headers.Location!.ToString());

        // The product really exists now.
        var read = await factory.CreateClient().GetAsync($"/api/v1/products/{id}");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [Fact]
    public async Task UpdatePrice_StaleRowVersion_Returns409()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var product = await TestData.CreateProductAsync(admin, price: 100m);
        var staleVersion = product.RowVersion;

        // First update uses the current RowVersion: succeeds and changes the row's version.
        var first = await admin.PutAsJsonAsync($"/api/v1/products/{product.Id}/price",
            new UpdatePriceRequest(150m, staleVersion), ApiJson.Options);
        // Second update reuses the OLD RowVersion: someone "else" changed the row in between.
        var second = await admin.PutAsJsonAsync($"/api/v1/products/{product.Id}/price",
            new UpdatePriceRequest(200m, staleVersion), ApiJson.Options);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var current = await TestData.GetProductAsync(admin, product.Id);
        Assert.Equal(150m, current.Price);   // the lost update did not overwrite anything
    }

    [Fact]
    public async Task GetByIdV2_ExistingProduct_ReturnsInStockField()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var product = await TestData.CreateProductAsync(admin, stock: 3);

        var response = await factory.CreateClient().GetAsync($"/api/v2/products/{product.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var v2 = await response.ReadJsonAsync<ProductV2Response>();
        Assert.True(v2.InStock);
        Assert.Equal(product.Id, v2.Id);
        Assert.Contains("INR", v2.DisplayPrice);
    }

    private static object NewProductBody() => new
    {
        name = "Integration test product",
        sku = "T-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
        category = "TestCategory",
        price = 250m,
        currency = "INR",
        initialStock = 10,
        description = "created by a test"
    };
}
