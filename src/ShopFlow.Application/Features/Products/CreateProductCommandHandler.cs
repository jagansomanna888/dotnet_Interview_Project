using ShopFlow.Application.Abstractions.Messaging;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Products;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.Features.Products;

/// <summary>Adds a product to the catalogue. The SKU must be unique.</summary>
internal sealed class CreateProductCommandHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> HandleAsync(CreateProductCommand command, CancellationToken cancellationToken)
    {
        // Product.Create upper-cases the SKU, so we check the normalised form too.
        var sku = command.Sku.Trim().ToUpperInvariant();

        // Duplicate = expected failure → Error.Conflict → HTTP 409 (Handbook §8.5, §12.1).
        // The unique index in SQL Server remains the final guard against a race (Handbook §15.1).
        if (await products.SkuExistsAsync(sku, cancellationToken))
            return Error.Conflict("Product.SkuExists", $"A product with SKU '{sku}' already exists.");

        var product = Product.Create(
            command.Name, sku, command.Category,
            new Money(command.Price, command.Currency),
            command.InitialStock, command.Description);

        products.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return product.Id;   // Guid → Result<Guid> (implicit conversion)
    }
}
