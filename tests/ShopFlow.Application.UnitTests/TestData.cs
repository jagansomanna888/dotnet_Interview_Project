using ShopFlow.Application.Features;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Small factory methods that build valid domain objects for the "Arrange" part of many tests.
/// Keeping them in ONE place means a change in a constructor needs one fix, not fifty (Handbook §17.4).
/// </summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    public static User Customer(string email = "customer@shopflow.local") =>
        User.Create(Email.Create(email).Value, "Test Customer", "hashed-password", Roles.Customer, "South");

    public static Product NewProduct(int stock = 10, decimal price = 500m) =>
        Product.Create("Mouse", "MS-100", "Accessories", new Money(price, "INR"), stock);

    public static AddressDto ShippingAddressDto() => new("12 MG Road", "Bengaluru", "KA", "560001", "IN");

    /// <summary>A placed (but unpaid) order for the given customer: one item worth 1000 INR.</summary>
    public static Order PlacedOrder(Guid customerId)
    {
        var order = Order.Create(customerId, new Address("12 MG Road", "Bengaluru", "KA", "560001", "IN"), "South", Now);
        order.AddItem(Guid.NewGuid(), "Keyboard", new Money(1000m, "INR"), 1);
        order.Place(Now);
        return order;
    }
}
