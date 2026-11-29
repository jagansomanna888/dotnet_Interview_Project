using FluentValidation;

namespace ShopFlow.Application.Features.Products;

internal sealed class UpdateProductPriceCommandValidator : AbstractValidator<UpdateProductPriceCommand>
{
    public UpdateProductPriceCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.NewPrice).GreaterThan(0m).WithMessage("Price must be greater than zero.");

        // Only "is it present". Whether it is valid Base64 is checked in the handler (decoding is the real test).
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required for optimistic concurrency.");
    }
}
