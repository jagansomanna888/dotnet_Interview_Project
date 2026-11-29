using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.Orders;
using ShopFlow.Domain.Orders.Discounts;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.UnitTests;

// =====================================================================================
//  HOW TO READ THE TESTS IN THIS PROJECT  (Handbook §17.1, §17.2)
//
//  UNIT test        = tests ONE class/method in isolation. No database, no network, no web server.
//                     Runs in milliseconds, so you can run thousands on every save.
//  INTEGRATION test = starts a real part of the system (ASP.NET Core host, real SQL Server in a container)
//                     and checks that the pieces work TOGETHER. Slower, but catches wiring bugs
//                     (see the separate integration test project, Handbook §17.3).
//  The "test pyramid": many unit tests at the bottom, fewer integration tests, very few end-to-end tests.
//
//  AAA = Arrange / Act / Assert – the three parts of every test:
//    Arrange: create the objects and data the test needs.
//    Act:     call the ONE thing under test.
//    Assert:  check the result. If the assertion fails, the test fails.
//
//  Naming: Method_Scenario_ExpectedResult, e.g. Ship_BeforePaid_ThrowsBusinessRuleException.
//  [Fact]   = a test with no parameters.
//  [Theory] = the same test body run once per [InlineData] row (data-driven test).
//  Each test gets a NEW instance of its test class, so tests cannot leak state into each other.
// =====================================================================================

/// <summary>
/// Concept: <b>testing a rich domain model</b>. All business rules live inside <see cref="Order"/>,
/// so we can test them with plain objects: no mocks, no database (Handbook §17.1).
/// </summary>
public class OrderTests
{
    // A fixed "now". The domain never calls DateTime.Now – time is passed IN – so tests are deterministic (Handbook §17.2).
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 10, 30, 0, TimeSpan.Zero);

    private static Address ShippingAddress() => new("12 MG Road", "Bengaluru", "KA", "560001", "IN");

    private static Money Inr(decimal amount) => new(amount, "INR");

    private static Order NewOrder(string currency = "INR") =>
        Order.Create(Guid.NewGuid(), ShippingAddress(), "South", Now, currency);

    /// <summary>Builds a placed order with one item worth 1000 INR. Shared "Arrange" helper.</summary>
    private static Order PlacedOrder()
    {
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Keyboard", Inr(1000), 1);
        order.Place(Now);
        return order;
    }

    /// <summary>Moves an order through its life cycle until it reaches <paramref name="status"/>.</summary>
    private static Order OrderInStatus(OrderStatus status)
    {
        var order = PlacedOrder();   // Pending + placed
        switch (status)
        {
            case OrderStatus.Pending:
                break;
            case OrderStatus.Paid:
                order.MarkAsPaid("PAY-1", Now);
                break;
            case OrderStatus.Shipped:
                order.MarkAsPaid("PAY-1", Now);
                order.Ship(Now);
                break;
            case OrderStatus.Delivered:
                order.MarkAsPaid("PAY-1", Now);
                order.Ship(Now);
                order.MarkDelivered(Now);
                break;
            case OrderStatus.Cancelled:
                order.Cancel("changed my mind", Now);
                break;
        }

        Assert.Equal(status, order.Status);   // guard: the helper itself must be correct
        return order;
    }

    // ------------------------------------------------------------------ creation

    [Fact]
    public void Create_ValidInput_GeneratesOrderNumberWithDateAndEightHexCharacters()
    {
        // Arrange + Act
        var order = NewOrder();

        // Assert – "ORD-yyyyMMdd-XXXXXXXX" where X is an upper-case hex digit taken from the Id.
        Assert.Matches(@"^ORD-20260115-[0-9A-F]{8}$", order.OrderNumber);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.False(order.IsPlaced);
    }

    [Fact]
    public void Create_LowerCaseCurrency_NormalisesToUpperCase()
    {
        // Act
        var order = NewOrder("usd");

        // Assert
        Assert.Equal("USD", order.Currency);
        Assert.Equal(Money.Zero("USD"), order.Total);
    }

    [Fact]
    public void Create_EmptyCustomerId_ThrowsArgumentException()
    {
        // Act + Assert – programmer error (bad argument), so an ArgumentException, not a business-rule failure.
        Assert.Throws<ArgumentException>(() =>
            Order.Create(Guid.Empty, ShippingAddress(), "South", Now));
    }

    // ------------------------------------------------------------------ items

    [Fact]
    public void AddItem_SameProductTwice_MergesIntoOneLineWithSummedQuantity()
    {
        // Arrange
        var order = NewOrder();
        var productId = Guid.NewGuid();

        // Act
        order.AddItem(productId, "Mouse", Inr(500), 2);
        order.AddItem(productId, "Mouse", Inr(500), 3);

        // Assert
        var line = Assert.Single(order.Items);   // exactly ONE line, not two
        Assert.Equal(5, line.Quantity);
        Assert.Equal(Inr(2500), order.Subtotal);
    }

    [Fact]
    public void AddItem_DifferentCurrencyThanOrder_ThrowsBusinessRuleException()
    {
        // Arrange – an INR order cannot contain a product priced in USD.
        var order = NewOrder("INR");

        // Act
        var exception = Assert.Throws<BusinessRuleException>(() =>
            order.AddItem(Guid.NewGuid(), "Imported cable", new Money(10, "USD"), 1));

        // Assert – we also check the message: it is part of the API response the client sees.
        Assert.Contains("INR", exception.Message);
        Assert.Contains("USD", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]   // the domain allows 1..100 per line
    public void AddItem_QuantityOutOfRange_ThrowsArgumentOutOfRangeException(int quantity)
    {
        // Arrange
        var order = NewOrder();

        // Act + Assert
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            order.AddItem(Guid.NewGuid(), "Mouse", Inr(500), quantity));
    }

    [Fact]
    public void AddItem_AfterOrderWasPlaced_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = PlacedOrder();

        // Act + Assert – a placed order is frozen.
        Assert.Throws<BusinessRuleException>(() =>
            order.AddItem(Guid.NewGuid(), "Late addition", Inr(100), 1));
    }

    // ------------------------------------------------------------------ discounts (Strategy pattern, Handbook §3.4)

    [Fact]
    public void ApplyDiscount_PercentageDiscount_ReducesTotalByPercentOfSubtotal()
    {
        // Arrange – 2 x 1000 = 2000 subtotal. A "FESTIVE10"-like policy gives 10 %.
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Keyboard", Inr(1000), 2);

        // Act
        order.ApplyDiscount(new PercentageDiscount("FESTIVE10", 10m));

        // Assert
        Assert.Equal("FESTIVE10", order.DiscountCode);
        Assert.Equal(Inr(200), order.DiscountAmount);
        Assert.Equal(Inr(1800), order.Total);
    }

    [Fact]
    public void ApplyDiscount_FlatDiscountAboveMinimum_SubtractsFlatAmount()
    {
        // Arrange
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Keyboard", Inr(1000), 1);

        // Act – "FLAT100": 100 off when the subtotal is at least 1000.
        order.ApplyDiscount(new FlatDiscount("FLAT100", 100m, 1000m));

        // Assert
        Assert.Equal(Inr(900), order.Total);
    }

    [Fact]
    public void ApplyDiscount_FlatDiscountBelowMinimum_GivesNoDiscount()
    {
        // Arrange – subtotal 999 is just under the 1000 minimum.
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Cable", Inr(999), 1);

        // Act
        order.ApplyDiscount(new FlatDiscount("FLAT100", 100m, 1000m));

        // Assert
        Assert.Equal(Money.Zero(), order.DiscountAmount);
        Assert.Equal(Inr(999), order.Total);
    }

    [Fact]
    public void ApplyDiscount_DiscountLargerThanSubtotal_TotalNeverGoesBelowZero()
    {
        // Arrange
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Cable", Inr(300), 1);

        // Act – a 5000 flat discount on a 300 order.
        order.ApplyDiscount(new FlatDiscount("HUGE", 5000m, 0m));

        // Assert
        Assert.Equal(Inr(300), order.DiscountAmount);   // clamped to the subtotal
        Assert.Equal(Money.Zero(), order.Total);
    }

    [Fact]
    public void ApplyDiscount_NoDiscountPolicy_LeavesDiscountCodeNull()
    {
        // Arrange
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Cable", Inr(300), 1);

        // Act – Null Object pattern: "no discount" is a real object, not null.
        order.ApplyDiscount(NoDiscount.Instance);

        // Assert
        Assert.Null(order.DiscountCode);
        Assert.Equal(Inr(300), order.Total);
    }

    // ------------------------------------------------------------------ Place

    [Fact]
    public void Place_WithoutItems_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = NewOrder();

        // Act + Assert
        Assert.Throws<BusinessRuleException>(() => order.Place(Now));
    }

    [Fact]
    public void Place_WithItems_RaisesOrderPlacedDomainEvent()
    {
        // Arrange
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Keyboard", Inr(1000), 2);

        // Act
        order.Place(Now);

        // Assert – the aggregate RECORDS the event; infrastructure stores it in the outbox later (Handbook §18.6).
        var domainEvent = Assert.IsType<OrderPlacedDomainEvent>(Assert.Single(order.DomainEvents));
        Assert.Equal(order.Id, domainEvent.OrderId);
        Assert.Equal(2000m, domainEvent.Total);
        Assert.True(order.IsPlaced);
        Assert.Equal(Now, order.PlacedAtUtc);
    }

    [Fact]
    public void Place_CalledTwice_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = PlacedOrder();

        // Act + Assert
        Assert.Throws<BusinessRuleException>(() => order.Place(Now));
    }

    // ------------------------------------------------------------------ payment (idempotency, Handbook §12.1)

    [Fact]
    public void MarkAsPaid_SamePaymentReferenceTwice_IsIdempotentAndRaisesEventOnce()
    {
        // Arrange
        var order = PlacedOrder();
        order.MarkAsPaid("FP-123", Now);

        // Act – a retried request delivers the same payment again.
        order.MarkAsPaid("FP-123", Now.AddMinutes(5));

        // Assert – still paid, paid-time unchanged, and only ONE OrderPaid event (plus the OrderPlaced one).
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Equal(Now, order.PaidAtUtc);
        Assert.Single(order.DomainEvents.OfType<OrderPaidDomainEvent>());
        Assert.Equal(2, order.DomainEvents.Count);
    }

    [Fact]
    public void MarkAsPaid_DifferentReferenceAfterPaid_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = PlacedOrder();
        order.MarkAsPaid("FP-123", Now);

        // Act + Assert – a DIFFERENT payment for an already paid order is a real problem, not a retry.
        Assert.Throws<BusinessRuleException>(() => order.MarkAsPaid("FP-999", Now));
    }

    [Fact]
    public void MarkAsPaid_BeforeOrderIsPlaced_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = NewOrder();
        order.AddItem(Guid.NewGuid(), "Keyboard", Inr(1000), 1);

        // Act + Assert
        Assert.Throws<BusinessRuleException>(() => order.MarkAsPaid("FP-1", Now));
    }

    // ------------------------------------------------------------------ state machine

    [Fact]
    public void Ship_BeforePaid_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = PlacedOrder();

        // Act
        var exception = Assert.Throws<BusinessRuleException>(() => order.Ship(Now));

        // Assert
        Assert.Contains("Pending", exception.Message);
    }

    [Fact]
    public void Ship_PaidOrder_SetsShippedAndRaisesEvent()
    {
        // Arrange
        var order = OrderInStatus(OrderStatus.Paid);

        // Act
        order.Ship(Now.AddDays(1));

        // Assert
        Assert.Equal(OrderStatus.Shipped, order.Status);
        Assert.Equal(Now.AddDays(1), order.ShippedAtUtc);
        Assert.Single(order.DomainEvents.OfType<OrderShippedDomainEvent>());
    }

    [Fact]
    public void Cancel_AfterShipped_ThrowsBusinessRuleException()
    {
        // Arrange
        var order = OrderInStatus(OrderStatus.Shipped);

        // Act + Assert
        Assert.Throws<BusinessRuleException>(() => order.Cancel("too late", Now));
    }

    [Fact]
    public void Cancel_PaidOrder_StoresReasonAndRaisesCancelledEvent()
    {
        // Arrange
        var order = OrderInStatus(OrderStatus.Paid);

        // Act
        order.Cancel("customer request", Now.AddHours(1));

        // Assert
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal("customer request", order.CancellationReason);
        var cancelled = Assert.Single(order.DomainEvents.OfType<OrderCancelledDomainEvent>());
        Assert.Equal("customer request", cancelled.Reason);
    }

    [Fact]
    public void Cancel_BlankReason_ThrowsArgumentException()
    {
        // Arrange
        var order = PlacedOrder();

        // Act + Assert
        Assert.Throws<ArgumentException>(() => order.Cancel("   ", Now));
    }

    // [Theory] + [InlineData]: ONE test body, many inputs. Each row shows up as its own test in the test runner (Handbook §17.2).
    // Rule under test: only Pending and Paid orders can be cancelled.
    [Theory]
    [InlineData(OrderStatus.Pending, true)]
    [InlineData(OrderStatus.Paid, true)]
    [InlineData(OrderStatus.Shipped, false)]
    [InlineData(OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    public void Cancel_FromStatus_FollowsTransitionRules(OrderStatus from, bool allowed)
    {
        // Arrange
        var order = OrderInStatus(from);

        // Act
        var act = () => order.Cancel("test", Now);

        // Assert
        if (allowed)
        {
            act();
            Assert.Equal(OrderStatus.Cancelled, order.Status);
        }
        else
        {
            Assert.Throws<BusinessRuleException>(act);
            Assert.Equal(from, order.Status);   // a rejected transition must NOT change the state
        }
    }

    // Rule under test: only Paid orders can be shipped.
    [Theory]
    [InlineData(OrderStatus.Pending, false)]
    [InlineData(OrderStatus.Paid, true)]
    [InlineData(OrderStatus.Shipped, false)]
    [InlineData(OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    public void Ship_FromStatus_FollowsTransitionRules(OrderStatus from, bool allowed)
    {
        // Arrange
        var order = OrderInStatus(from);

        // Act + Assert
        if (allowed)
        {
            order.Ship(Now);
            Assert.Equal(OrderStatus.Shipped, order.Status);
        }
        else
        {
            Assert.Throws<BusinessRuleException>(() => order.Ship(Now));
        }
    }

    // Rule under test: only Shipped orders can be delivered.
    [Theory]
    [InlineData(OrderStatus.Pending, false)]
    [InlineData(OrderStatus.Paid, false)]
    [InlineData(OrderStatus.Shipped, true)]
    [InlineData(OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    public void MarkDelivered_FromStatus_FollowsTransitionRules(OrderStatus from, bool allowed)
    {
        // Arrange
        var order = OrderInStatus(from);

        // Act + Assert
        if (allowed)
        {
            order.MarkDelivered(Now);
            Assert.Equal(OrderStatus.Delivered, order.Status);
        }
        else
        {
            Assert.Throws<BusinessRuleException>(() => order.MarkDelivered(Now));
        }
    }
}
