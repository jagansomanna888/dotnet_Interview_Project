using System.Net;
using System.Net.Http.Json;
using ShopFlow.Api.IntegrationTests.Infrastructure;
using ShopFlow.Application.Features;

namespace ShopFlow.Api.IntegrationTests.Tests;

/// <summary>
/// Proves the order workflow with real database transactions: placing with a discount, owner-only reads (404 for others),
/// idempotent payment (Handbook §12.1), resource-based authorization on shipping by region (Handbook §13.3),
/// state rules (cancel after ship = 422), stock check (422) and bad discount code (400).
/// Seeded customer and manager.south are in region South, manager.north in North, so a South order cannot be shipped by North.
/// </summary>
[Collection("api")]
public sealed class OrdersTests(ShopFlowApiFactory factory)
{
    [Fact]
    public async Task Place_TwoSeededProductsWithFestive10_Returns201AndTotalIs90PercentOfSubtotal()
    {
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var mouse = await TestData.GetSeededProductAsync(customer, "MOUSE-001");
        var hub = await TestData.GetSeededProductAsync(customer, "HUB-USBC-7");

        var response = await TestData.PlaceOrderRawAsync(customer, [(mouse.Id, 1), (hub.Id, 1)], "FESTIVE10");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var placed = await response.ReadJsonAsync<PlaceOrderResponse>();

        var details = await (await customer.GetAsync($"/api/v1/orders/{placed.OrderId}")).ReadJsonAsync<OrderDetailsDto>();
        Assert.Equal(mouse.Price + hub.Price, details.Subtotal);
        Assert.Equal(details.Subtotal * 0.9m, details.Total);
        Assert.Equal(details.Total, placed.Total);
        Assert.Equal("FESTIVE10", details.DiscountCode);
    }

    [Fact]
    public async Task GetById_AsOwner_Returns200_AsOtherCustomer_Returns404()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var owner = await factory.CreateClientAs(SeededUser.Customer);
        var product = await TestData.CreateProductAsync(admin);
        var order = await TestData.PlaceOrderAsync(owner, [(product.Id, 1)]);

        var other = factory.CreateClientWithToken((await factory.CreateClient().RegisterNewCustomerAsync()).AccessToken);

        var asOwner = await owner.GetAsync($"/api/v1/orders/{order.OrderId}");
        var asOther = await other.GetAsync($"/api/v1/orders/{order.OrderId}");

        Assert.Equal(HttpStatusCode.OK, asOwner.StatusCode);
        // 404 (not 403) so a stranger cannot learn that the order id exists (Handbook §13.5).
        Assert.Equal(HttpStatusCode.NotFound, asOther.StatusCode);
    }

    [Fact]
    public async Task Pay_CalledTwiceWithFakepay_ReturnsSamePaymentReference()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var product = await TestData.CreateProductAsync(admin);
        var order = await TestData.PlaceOrderAsync(customer, [(product.Id, 1)]);
        var url = $"/api/v1/orders/{order.OrderId}/pay";

        var first = await customer.PostAsJsonAsync(url, new { provider = "fakepay" }, ApiJson.Options);
        var second = await customer.PostAsJsonAsync(url, new { provider = "fakepay" }, ApiJson.Options);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var firstReceipt = await first.ReadJsonAsync<PaymentReceiptDto>();
        var secondReceipt = await second.ReadJsonAsync<PaymentReceiptDto>();
        Assert.False(string.IsNullOrWhiteSpace(firstReceipt.PaymentReference));
        Assert.Equal(firstReceipt.PaymentReference, secondReceipt.PaymentReference);   // idempotent: no second charge
    }

    [Fact]
    public async Task Ship_ManagerFromOtherRegion_Returns403()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var northManager = await factory.CreateClientAs(SeededUser.ManagerNorth);
        var orderId = await TestData.CreatePaidOrderAsync(admin, customer);   // South order

        var response = await northManager.PostAsync($"/api/v1/orders/{orderId}/ship", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Ship_ManagerFromSameRegion_ReturnsSuccess()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var southManager = await factory.CreateClientAs(SeededUser.ManagerSouth);
        var orderId = await TestData.CreatePaidOrderAsync(admin, customer);

        var response = await southManager.PostAsync($"/api/v1/orders/{orderId}/ship", content: null);

        Assert.True(response.IsSuccessStatusCode, $"Expected 2xx but got {(int)response.StatusCode}");
        var details = await (await customer.GetAsync($"/api/v1/orders/{orderId}")).ReadJsonAsync<OrderDetailsDto>();
        Assert.Equal("Shipped", details.Status);
    }

    [Fact]
    public async Task Cancel_AfterShipped_Returns422()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var southManager = await factory.CreateClientAs(SeededUser.ManagerSouth);
        var orderId = await TestData.CreatePaidOrderAsync(admin, customer);
        (await southManager.PostAsync($"/api/v1/orders/{orderId}/ship", content: null)).EnsureSuccessStatusCode();

        var response = await customer.PostAsJsonAsync($"/api/v1/orders/{orderId}/cancel", new { reason = "changed my mind" }, ApiJson.Options);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);   // Order.Cancel throws BusinessRuleException
    }

    [Fact]
    public async Task Place_QuantityAboveStock_Returns422()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var product = await TestData.CreateProductAsync(admin, stock: 1);

        var response = await TestData.PlaceOrderRawAsync(customer, [(product.Id, 2)]);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        // The failed transaction rolled back: stock is unchanged.
        Assert.Equal(1, (await TestData.GetProductAsync(admin, product.Id)).StockQuantity);
    }

    [Fact]
    public async Task Place_UnknownDiscountCode_Returns400()
    {
        var admin = await factory.CreateClientAs(SeededUser.Admin);
        var customer = await factory.CreateClientAs(SeededUser.Customer);
        var product = await TestData.CreateProductAsync(admin);

        var response = await TestData.PlaceOrderRawAsync(customer, [(product.Id, 1)], "NOSUCHCODE");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
