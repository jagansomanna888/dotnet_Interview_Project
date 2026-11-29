using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Soft delete: the row stays in the database with IsDeleted = 1, so old orders still point at a real product
/// and a global query filter hides it from normal queries (Handbook §14.9).
/// </summary>
internal sealed class DeleteProductCommandHandler(
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICacheService cache) : ICommandHandler<DeleteProductCommand>
{
    public async Task<Result> HandleAsync(DeleteProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(command.ProductId, cancellationToken);
        if (product is null)
            return Error.NotFound("Product.NotFound", $"Product '{command.ProductId}' was not found.");

        products.Remove(product);   // the interceptor turns this DELETE into an UPDATE
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await ProductCache.InvalidateAsync(cache, product.Id, cancellationToken);
        return Result.Success();
    }
}
