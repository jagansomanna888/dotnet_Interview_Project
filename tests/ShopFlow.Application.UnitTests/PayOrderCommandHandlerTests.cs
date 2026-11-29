using Microsoft.Extensions.Time.Testing;
using Moq;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Features.Orders;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Orders;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Concept: <b>idempotency</b> and <b>"this must NOT happen" verification</b> (<c>Times.Never</c>) (Handbook §12.1, §17.2).
/// The most important check for a payment handler is that the card is never charged twice.
/// </summary>
public class PayOrderCommandHandlerTests
{
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IPaymentGatewayFactory> _gatewayFactory = new();
    private readonly Mock<IPaymentGateway> _gateway = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly FakeTimeProvider _time = new(TestData.Now);

    private readonly PayOrderCommandHandler _handler;

    public PayOrderCommandHandlerTests()
    {
        _gateway.SetupGet(g => g.Name).Returns("fakepay");
        _gatewayFactory.Setup(f => f.Get("fakepay")).Returns(_gateway.Object);
        _gatewayFactory.SetupGet(f => f.SupportedProviders).Returns(new[] { "fakepay", "simcard" });

        _handler = new PayOrderCommandHandler(
            _orders.Object, _currentUser.Object, _gatewayFactory.Object, _unitOfWork.Object, _time);
    }

    /// <summary>Arranges a placed order owned by the current (logged-in) user.</summary>
    private Order ArrangeOwnOrder()
    {
        var customerId = Guid.NewGuid();
        var order = TestData.PlacedOrder(customerId);

        _currentUser.SetupGet(c => c.UserId).Returns((Guid?)customerId);
        _orders.Setup(r => r.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        return order;
    }

    [Fact]
    public async Task HandleAsync_PaymentSucceeds_MarksOrderPaidAndSavesOnce()
    {
        // Arrange
        var order = ArrangeOwnOrder();
        PaymentRequest? sentRequest = null;
        _gateway
            .Setup(g => g.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PaymentRequest, CancellationToken>((request, _) => sentRequest = request)
            .ReturnsAsync(PaymentResult.Success("FP-ABC12345"));

        // Act
        var result = await _handler.HandleAsync(new PayOrderCommand(order.Id, "fakepay"), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("FP-ABC12345", result.Value.PaymentReference);
        Assert.Equal(OrderStatus.Paid, order.Status);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);

        // The idempotency key is derived from the order id, so a retry sends the SAME key (Handbook §20.4).
        Assert.NotNull(sentRequest);
        Assert.Equal($"order-{order.Id}", sentRequest!.IdempotencyKey);
        Assert.Equal(1000m, sentRequest.Amount);
    }

    [Fact]
    public async Task HandleAsync_OrderAlreadyPaid_ReturnsExistingReceiptAndNeverChargesAgain()
    {
        // Arrange – the order was already paid with reference "FP-OLD".
        var order = ArrangeOwnOrder();
        order.MarkAsPaid("FP-OLD", TestData.Now);

        // Act – a client retries the request after a timeout.
        var result = await _handler.HandleAsync(new PayOrderCommand(order.Id, "fakepay"), CancellationToken.None);

        // Assert – success with the ORIGINAL reference …
        Assert.True(result.IsSuccess);
        Assert.Equal("FP-OLD", result.Value.PaymentReference);

        // … and, most important, the customer was NOT charged a second time.
        _gateway.Verify(g => g.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_UnknownProvider_ReturnsValidationErrorListingSupportedProviders()
    {
        // Arrange – _gatewayFactory.Get("paypal") returns null (the mock default for reference types).
        var order = ArrangeOwnOrder();

        // Act
        var result = await _handler.HandleAsync(new PayOrderCommand(order.Id, "paypal"), CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Payment.UnknownProvider", result.Error.Code);
        Assert.Contains("fakepay", result.Error.Message);
        Assert.Equal(OrderStatus.Pending, order.Status);
    }

    [Fact]
    public async Task HandleAsync_GatewayDeclinesPayment_ReturnsBusinessRuleErrorAndLeavesOrderUnpaid()
    {
        // Arrange
        var order = ArrangeOwnOrder();
        _gateway
            .Setup(g => g.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaymentResult.Failed("Card declined"));

        // Act
        var result = await _handler.HandleAsync(new PayOrderCommand(order.Id, "fakepay"), CancellationToken.None);

        // Assert – a declined card is an EXPECTED outcome: a failed Result, not an exception (Handbook §8.5).
        Assert.True(result.IsFailure);
        Assert.Equal("Payment.Failed", result.Error.Code);
        Assert.Equal("Card declined", result.Error.Message);
        Assert.Equal(OrderStatus.Pending, order.Status);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_OrderBelongsToSomeoneElse_ReturnsForbiddenAndNeverCharges()
    {
        // Arrange – the order exists, but the logged-in user is a different customer (broken access control check, Handbook §13.5).
        var order = TestData.PlacedOrder(Guid.NewGuid());
        _currentUser.SetupGet(c => c.UserId).Returns((Guid?)Guid.NewGuid());
        _orders.Setup(r => r.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);

        // Act
        var result = await _handler.HandleAsync(new PayOrderCommand(order.Id, "fakepay"), CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        _gateway.Verify(g => g.ChargeAsync(It.IsAny<PaymentRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_OrderNotFound_ReturnsNotFound()
    {
        // Arrange – _orders returns null by default.
        var command = new PayOrderCommand(Guid.NewGuid(), "fakepay");

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }
}
