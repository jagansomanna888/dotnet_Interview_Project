using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Orders;
using ShopFlow.Application.Features.Products;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Features.Orders;

/// <summary>
/// The main write use case: a customer turns a list of (product, quantity) into a placed order.
/// </summary>
internal sealed class PlaceOrderCommandHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IProductRepository products,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    IDiscountPolicyFactory discountPolicyFactory,
    ICacheService cache,
    TimeProvider timeProvider) : ICommandHandler<PlaceOrderCommand, PlaceOrderResponse>
{
    public async Task<Result<PlaceOrderResponse>> HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        // The customer id comes from the JWT, NEVER from the request body (Handbook §13.5 broken access control).
        if (currentUser.UserId is not { } customerId)
            return Error.Unauthorized("Auth.NotAuthenticated", "You must be logged in to place an order.");

        var customer = await users.GetByIdAsync(customerId, cancellationToken);
        if (customer is null)
            return Error.Unauthorized("Auth.UserNotFound", "The account for this token no longer exists.");

        // Resolve the discount BEFORE opening a transaction: failing fast on a typo'd coupon needs no database work.
        // (Resolve returns NoDiscount for null/empty and null for an unknown code.)
        var discount = discountPolicyFactory.Resolve(command.DiscountCode);
        if (discount is null)
            return Error.Validation("Discount.Unknown", $"Discount code '{command.DiscountCode}' is not valid.");

        var now = timeProvider.GetUtcNow();
        var address = new Address(
            command.ShippingAddress.Line1, command.ShippingAddress.City, command.ShippingAddress.State,
            command.ShippingAddress.PostalCode, command.ShippingAddress.Country);

        // Everything below happens in ONE database transaction: stock removal + order insert succeed or fail together
        // (Handbook §14.6, §20.3 "last item" race). The delegate may be re-run by the SQL retry strategy after a transient
        // error, so it creates the Order and loads the products INSIDE – never reuse objects from before the transaction.
        var result = await unitOfWork.ExecuteInTransactionAsync<Result<PlaceOrderResponse>>(async ct =>
        {
            // Handbook §14.5 – N+1 problem: ONE query "WHERE Id IN (...)" for all products,
            // instead of calling GetByIdAsync once per line (N extra round trips).
            var productIds = command.Items.Select(i => i.ProductId).Distinct().ToList();
            var loaded = await products.GetByIdsAsync(productIds, ct);
            var productsById = loaded.ToDictionary(p => p.Id);   // O(1) lookups below (Handbook §4.1)

            var missing = productIds.Where(id => !productsById.ContainsKey(id)).ToList();
            if (missing.Count > 0)
                return Error.NotFound("Product.NotFound", $"Product(s) not found: {string.Join(", ", missing)}.");

            var order = Order.Create(customer.Id, address, customer.Region, now);

            foreach (var item in command.Items)
            {
                var product = productsById[item.ProductId];

                // Business rules live in the entities: RemoveStock throws BusinessRuleException when stock is too low (→ HTTP 422).
                product.RemoveStock(item.Quantity);

                // The order stores a SNAPSHOT of name and price, so later price changes do not change this order.
                order.AddItem(product.Id, product.Name, product.Price, item.Quantity);
            }

            order.ApplyDiscount(discount);
            order.Place(now);   // raises OrderPlacedDomainEvent → saved to the outbox with this same transaction (Handbook §18.6)

            orders.Add(order);
            await unitOfWork.SaveChangesAsync(ct);

            return new PlaceOrderResponse(order.Id, order.OrderNumber, order.Total.Amount, order.Currency);
        }, cancellationToken);

        if (result.IsFailure)
            return result;

        // Stock changed, so cached product pages are stale. Invalidate AFTER the commit (Handbook §16.1).
        foreach (var productId in command.Items.Select(i => i.ProductId).Distinct())
            await ProductCache.InvalidateAsync(cache, productId, cancellationToken);
        // ProductCache lives in the Products folder; both are "internal" in the same assembly, so sharing it is fine.

        return result;
    }
}
