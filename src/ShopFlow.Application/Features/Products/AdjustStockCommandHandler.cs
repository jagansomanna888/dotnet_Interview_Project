using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>Adds (positive quantity) or removes (negative quantity) stock.</summary>
internal sealed class AdjustStockCommandHandler(
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICacheService cache) : ICommandHandler<AdjustStockCommand>
{
    public async Task<Result> HandleAsync(AdjustStockCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(command.ProductId, cancellationToken);
        if (product is null)
            return Error.NotFound("Product.NotFound", $"Product '{command.ProductId}' was not found.");

        // Switch statement with relational patterns (Handbook §9.2). The entity enforces "never below zero"
        // and raises ProductStockLowDomainEvent when stock gets low.
        switch (command.Quantity)
        {
            case > 0:
                product.AddStock(command.Quantity);
                break;
            case < 0:
                product.RemoveStock(-command.Quantity);
                break;
            default:
                return Error.Validation("Product.ZeroAdjustment", "Quantity must not be zero.");
        }

        // No RowVersion in this command: EF Core still compares the version it loaded a moment ago, so a clash
        // between the load and this save is detected and reported as 409 (Handbook §14.7).
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await ProductCache.InvalidateAsync(cache, product.Id, cancellationToken);
        return Result.Success();
    }
}
