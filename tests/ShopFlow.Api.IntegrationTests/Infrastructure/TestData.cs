using System.Net.Http.Json;
using ShopFlow.Application.Common;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Products;

namespace ShopFlow.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Helpers that create the data a test needs through the public API. Every test builds its own data
/// (unique SKUs, new orders) so tests stay independent of each other and of execution order.
/// </summary>
public static class TestData
{
    public static readonly AddressDto Address = new("12 MG Road", "Bengaluru", "Karnataka", "560001", "IN");

    /// <summary>Creates a product through POST /api/v1/products (as Admin) with a unique SKU and returns it.</summary>
    public static async Task<ProductDto> CreateProductAsync(HttpClient admin, int stock = 50, decimal price = 500m)
    {
        var sku = "T-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var command = new CreateProductCommand($"Test product {sku}", sku, "TestCategory", price, "INR", stock, "created by integration test");

        var created = await admin.PostAsJsonAsync("/api/v1/products", command, ApiJson.Options);
        created.EnsureSuccessStatusCode();
        var id = await created.ReadJsonAsync<Guid>();

        return await GetProductAsync(admin, id);
    }

    public static async Task<ProductDto> GetProductAsync(HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/api/v1/products/{id}");
        response.EnsureSuccessStatusCode();
        return await response.ReadJsonAsync<ProductDto>();
    }

    /// <summary>Finds a seeded product by SKU (e.g. "MOUSE-001") in the public product list.</summary>
    public static async Task<ProductDto> GetSeededProductAsync(HttpClient client, string sku)
    {
        var response = await client.GetAsync("/api/v1/products?pageSize=100");
        response.EnsureSuccessStatusCode();
        var page = await response.ReadJsonAsync<PagedResult<ProductDto>>();
        return page.Items.Single(p => p.Sku == sku);
    }

    /// <summary>Places an order (1 unit of each product unless quantities are given) and returns the HTTP response.</summary>
    public static Task<HttpResponseMessage> PlaceOrderRawAsync(
        HttpClient customer, IEnumerable<(Guid ProductId, int Quantity)> items, string? discountCode = null)
    {
        var body = new
        {
            items = items.Select(i => new PlaceOrderItem(i.ProductId, i.Quantity)).ToList(),
            shippingAddress = Address,
            discountCode
        };
        return customer.PostAsJsonAsync("/api/v1/orders", body, ApiJson.Options);
    }

    /// <summary>Places an order that must succeed and returns the response body.</summary>
    public static async Task<PlaceOrderResponse> PlaceOrderAsync(
        HttpClient customer, IEnumerable<(Guid ProductId, int Quantity)> items, string? discountCode = null)
    {
        var response = await PlaceOrderRawAsync(customer, items, discountCode);
        response.EnsureSuccessStatusCode();
        return await response.ReadJsonAsync<PlaceOrderResponse>();
    }

    /// <summary>Places a one-line order on a fresh product and pays it, giving a PAID order ready to ship.</summary>
    public static async Task<Guid> CreatePaidOrderAsync(HttpClient admin, HttpClient customer)
    {
        var product = await CreateProductAsync(admin);
        var order = await PlaceOrderAsync(customer, [(product.Id, 1)]);
        var pay = await customer.PostAsJsonAsync($"/api/v1/orders/{order.OrderId}/pay", new { provider = "fakepay" }, ApiJson.Options);
        pay.EnsureSuccessStatusCode();
        return order.OrderId;
    }
}
