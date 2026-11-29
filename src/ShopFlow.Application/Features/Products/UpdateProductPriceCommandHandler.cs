using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Features.Products;

/// <summary>
/// Changes a product price using <b>optimistic concurrency</b> (Handbook §14.7, §20.3).
/// </summary>
/// <remarks>
/// The client sends the RowVersion it saw when it loaded the product. If somebody else changed the row meanwhile,
/// SaveChanges throws <c>ConcurrencyConflictException</c> (HTTP 409) and nobody's edit is silently overwritten ("lost update").
/// </remarks>
internal sealed class UpdateProductPriceCommandHandler(
    IProductRepository products,
    IUnitOfWork unitOfWork,
    ICacheService cache) : ICommandHandler<UpdateProductPriceCommand>
{
    public async Task<Result> HandleAsync(UpdateProductPriceCommand command, CancellationToken cancellationToken)
    {
        if (!ProductCache.TryDecodeRowVersion(command.RowVersion, out var rowVersion))
            return Error.Validation("Product.InvalidRowVersion", "RowVersion must be the Base64 value returned by the API.");

        var product = await products.GetByIdAsync(command.ProductId, cancellationToken);
        if (product is null)
            return Error.NotFound("Product.NotFound", $"Product '{command.ProductId}' was not found.");

        // Tell EF Core: "compare against THIS version, not the one you just loaded" (Handbook §14.7).
        products.SetExpectedRowVersion(product, rowVersion);

        // Keep the product's own currency; the business rule (price > 0) is enforced inside the entity.
        product.ChangePrice(new Money(command.NewPrice, product.Price.Currency));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Cache-aside: remove AFTER the database commit, otherwise a reader could re-cache the old price (Handbook §16.1).
        await ProductCache.InvalidateAsync(cache, product.Id, cancellationToken);
        return Result.Success();
    }
}
