using FluentValidation;

namespace ShopFlow.Application.Features.Products;

internal sealed class GetProductPriceInCurrencyQueryValidator : AbstractValidator<GetProductPriceInCurrencyQuery>
{
    public GetProductPriceInCurrencyQueryValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.TargetCurrency).NotEmpty().Length(3).WithMessage("Target currency must be a 3-letter ISO code.");
    }
}
