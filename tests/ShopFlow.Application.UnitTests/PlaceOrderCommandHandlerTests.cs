using Microsoft.Extensions.Time.Testing;
using Moq;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Common;
using ShopFlow.Application.Discounts;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Orders;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.Users;

namespace ShopFlow.Application.UnitTests;

// =====================================================================================
//  UNIT vs INTEGRATION tests, and AAA  (Handbook §17.1, §17.2)
//
//  A handler unit test checks ONLY the handler's own logic. Everything it talks to (repositories, unit of work,
//  cache, current user) is replaced by a MOCK: a fake object created by Moq that
//    1. returns the values we configure:            mock.Setup(x => x.Method(...)).ReturnsAsync(value)
//    2. records every call so we can check it:      mock.Verify(x => x.Method(...), Times.Once)
//  Because nothing real is used, the tests are fast and never depend on a database or the network.
//  That is why the Application layer depends on INTERFACES (Dependency Inversion, Handbook §3.1 "D").
//
//  The OTHER side of the coin – "does the SQL really work, does the HTTP pipeline really return 401?" – is tested by
//  integration tests with a real host and database (Handbook §17.3). Mocks cannot find mapping or SQL bugs.
//
//  Time: the handler asks a TimeProvider for "now". We give it a FakeTimeProvider that always says the same instant,
//  so the test result never depends on the real clock (Handbook §17.2).
// =====================================================================================

/// <summary>
/// Concept: <b>mocking dependencies with Moq</b> and verifying interactions. The real
/// <see cref="DiscountPolicyFactory"/> is used on purpose: it is pure logic with no I/O, so mocking it would add nothing.
/// </summary>
public class PlaceOrderCommandHandlerTests
{
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly FakeTimeProvider _time = new(TestData.Now);

    private readonly PlaceOrderCommandHandler _handler;

    // xUnit creates a NEW instance of the test class for every test, so these mocks start fresh each time.
    public PlaceOrderCommandHandlerTests()
    {
        // The real IUnitOfWork opens a database transaction and runs the delegate inside it.
        // Our fake just runs the delegate directly, so the handler's transactional code is executed for real.
        // The signature must match the generic method: ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>>, CancellationToken).
        _unitOfWork
            .Setup(u => u.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<Result<PlaceOrderResponse>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((Func<CancellationToken, Task<Result<PlaceOrderResponse>>> operation, CancellationToken ct) => operation(ct));

        _handler = new PlaceOrderCommandHandler(
            _currentUser.Object,
            _users.Object,
            _products.Object,
            _orders.Object,
            _unitOfWork.Object,
            new DiscountPolicyFactory(),
            _cache.Object,
            _time);
    }

    /// <summary>Arranges a logged-in customer and a product that the repository will return.</summary>
    private (User Customer, Product Product) ArrangeLoggedInCustomerAndProduct(int stock = 10)
    {
        var customer = TestData.Customer();
        var product = TestData.NewProduct(stock);

        _currentUser.SetupGet(c => c.UserId).Returns((Guid?)customer.Id);
        _users.Setup(r => r.GetByIdAsync(customer.Id, It.IsAny<CancellationToken>())).ReturnsAsync(customer);

        IReadOnlyList<Product> found = new List<Product> { product };
        _products
            .Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(found);

        return (customer, product);
    }

    private static PlaceOrderCommand CommandFor(Guid productId, int quantity, string? discountCode = null) =>
        new([new PlaceOrderItem(productId, quantity)], TestData.ShippingAddressDto(), discountCode);

    [Fact]
    public async Task HandleAsync_ValidOrder_SavesOrderOnceAndReducesStock()
    {
        // Arrange
        var (_, product) = ArrangeLoggedInCustomerAndProduct(stock: 10);
        Order? savedOrder = null;
        _orders.Setup(r => r.Add(It.IsAny<Order>())).Callback<Order>(o => savedOrder = o);   // capture the argument

        // Act
        var result = await _handler.HandleAsync(CommandFor(product.Id, 2), CancellationToken.None);

        // Assert – result
        Assert.True(result.IsSuccess);
        Assert.Equal(1000m, result.Value.Total);   // 2 x 500
        Assert.StartsWith("ORD-20260115-", result.Value.OrderNumber);   // date comes from the FakeTimeProvider

        // Assert – state change on the entity: stock went from 10 to 8
        Assert.Equal(8, product.StockQuantity);

        // Assert – interactions: the order was added once, and the unit of work committed once
        Assert.NotNull(savedOrder);
        Assert.True(savedOrder!.IsPlaced);
        _orders.Verify(r => r.Add(It.IsAny<Order>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_ValidOrder_InvalidatesCachedProduct()
    {
        // Arrange
        var (_, product) = ArrangeLoggedInCustomerAndProduct();

        // Act
        await _handler.HandleAsync(CommandFor(product.Id, 1), CancellationToken.None);

        // Assert – stock changed, so the cache entry for this product must be removed (Handbook §16.1).
        _cache.Verify(c => c.RemoveAsync(CacheKeys.Product(product.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_ValidDiscountCode_AppliesDiscountToTotal()
    {
        // Arrange – FESTIVE10 = 10 %. Code is typed in lower case on purpose.
        var (_, product) = ArrangeLoggedInCustomerAndProduct();

        // Act
        var result = await _handler.HandleAsync(CommandFor(product.Id, 2, "festive10"), CancellationToken.None);

        // Assert – 1000 minus 10 % = 900
        Assert.True(result.IsSuccess);
        Assert.Equal(900m, result.Value.Total);
    }

    [Fact]
    public async Task HandleAsync_NotAuthenticated_ReturnsUnauthorizedAndTouchesNothing()
    {
        // Arrange – ICurrentUser.UserId returns null by default (loose mock).
        var command = CommandFor(Guid.NewGuid(), 1);

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        _users.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _orders.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_TokenUserNoLongerExists_ReturnsUnauthorized()
    {
        // Arrange – the JWT is valid but the user row was deleted. _users returns null by default.
        _currentUser.SetupGet(c => c.UserId).Returns((Guid?)Guid.NewGuid());

        // Act
        var result = await _handler.HandleAsync(CommandFor(Guid.NewGuid(), 1), CancellationToken.None);

        // Assert
        Assert.Equal("Auth.UserNotFound", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task HandleAsync_ProductDoesNotExist_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange – the repository finds NO products.
        ArrangeLoggedInCustomerAndProduct();
        IReadOnlyList<Product> none = [];
        _products
            .Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(none);

        // Act
        var result = await _handler.HandleAsync(CommandFor(Guid.NewGuid(), 1), CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Equal("Product.NotFound", result.Error.Code);
        _orders.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_InsufficientStock_ThrowsBusinessRuleExceptionAndSavesNothing()
    {
        // Arrange – only 1 in stock, customer wants 5. The ENTITY enforces the rule by throwing (→ HTTP 422 in the API).
        var (_, product) = ArrangeLoggedInCustomerAndProduct(stock: 1);

        // Act + Assert – exceptions are asserted by passing the call as a lambda; "await" the async variant.
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _handler.HandleAsync(CommandFor(product.Id, 5), CancellationToken.None));

        // The transaction delegate threw before SaveChanges, so nothing was committed.
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _orders.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_UnknownDiscountCode_ReturnsValidationErrorBeforeOpeningTransaction()
    {
        // Arrange
        var (_, product) = ArrangeLoggedInCustomerAndProduct();

        // Act
        var result = await _handler.HandleAsync(CommandFor(product.Id, 1, "NOT-A-CODE"), CancellationToken.None);

        // Assert – fail fast: no database work was started for a typo'd coupon.
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Discount.Unknown", result.Error.Code);
        _unitOfWork.Verify(
            u => u.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<Result<PlaceOrderResponse>>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Equal(10, product.StockQuantity);   // stock untouched
    }
}
