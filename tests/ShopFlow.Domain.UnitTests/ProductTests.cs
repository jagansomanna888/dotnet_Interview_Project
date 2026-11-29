using ShopFlow.Domain.Exceptions;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Domain.UnitTests;

/// <summary>
/// Concept: <b>guarding invariants</b> – the entity itself refuses to reach an invalid state (stock below zero)
/// and announces important changes with a domain event (Handbook §18.6).
/// </summary>
public class ProductTests
{
    private static Product ProductWithStock(int stock) =>
        Product.Create("Mouse", "  ms-100 ", "Accessories", new Money(500m, "INR"), stock);

    [Fact]
    public void Create_TrimsAndNormalisesSku()
    {
        // Act
        var product = ProductWithStock(10);

        // Assert
        Assert.Equal("MS-100", product.Sku);
    }

    [Fact]
    public void RemoveStock_MoreThanAvailable_ThrowsBusinessRuleException()
    {
        // Arrange
        var product = ProductWithStock(3);

        // Act
        var exception = Assert.Throws<BusinessRuleException>(() => product.RemoveStock(4));

        // Assert – the rule failed, so nothing changed.
        Assert.Equal(3, product.StockQuantity);
        Assert.Contains("3", exception.Message);
    }

    [Fact]
    public void RemoveStock_ExactlyAllStock_LeavesZero()
    {
        // Arrange
        var product = ProductWithStock(3);

        // Act
        product.RemoveStock(3);

        // Assert
        Assert.Equal(0, product.StockQuantity);
    }

    [Fact]
    public void RemoveStock_ReachesLowStockThreshold_RaisesLowStockEvent()
    {
        // Arrange – 10 in stock; removing 5 leaves 5 = the threshold.
        var product = ProductWithStock(10);

        // Act
        product.RemoveStock(5);

        // Assert
        var lowStock = Assert.IsType<ProductStockLowDomainEvent>(Assert.Single(product.DomainEvents));
        Assert.Equal(Product.LowStockThreshold, lowStock.RemainingStock);
        Assert.Equal("MS-100", lowStock.Sku);
    }

    [Fact]
    public void RemoveStock_StaysAboveThreshold_RaisesNoEvent()
    {
        // Arrange
        var product = ProductWithStock(10);

        // Act – 6 left, one above the threshold.
        product.RemoveStock(4);

        // Assert
        Assert.Empty(product.DomainEvents);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void AddStock_NonPositiveQuantity_ThrowsArgumentOutOfRangeException(int quantity)
    {
        var product = ProductWithStock(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => product.AddStock(quantity));
    }

    [Fact]
    public void ChangePrice_ZeroPrice_ThrowsBusinessRuleException()
    {
        var product = ProductWithStock(10);

        Assert.Throws<BusinessRuleException>(() => product.ChangePrice(Money.Zero("INR")));
    }
}
