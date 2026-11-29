using FluentValidation;

namespace ShopFlow.Application.Features.Products;

internal sealed class AdjustStockCommandValidator : AbstractValidator<AdjustStockCommand>
{
    public AdjustStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();

        RuleFor(x => x.Quantity)
            .NotEqual(0).WithMessage("Quantity must not be zero.")
            .InclusiveBetween(-1000, 1000).WithMessage("Quantity must be between -1000 and 1000.");   // guards against typos like 1000000
    }
}
