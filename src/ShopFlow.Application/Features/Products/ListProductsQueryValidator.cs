using FluentValidation;

namespace ShopFlow.Application.Features.Products;

internal sealed class ListProductsQueryValidator : AbstractValidator<ListProductsQuery>
{
    private static readonly string[] SortFields = ["name", "price", "stock"];

    public ListProductsQueryValidator()
    {
        RuleFor(x => x.Filter).NotNull();

        // When(): nested rules run only if the filter object exists, otherwise we would hit a NullReferenceException.
        When(x => x.Filter is not null, () =>
        {
            RuleFor(x => x.Filter.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.Filter.PageSize).InclusiveBetween(1, 100);   // upper limit protects the database (Handbook §12.10)

            // Whitelist, never pass a client string into ORDER BY (SQL injection, Handbook §13.5).
            RuleFor(x => x.Filter.SortBy)
                .Must(sort => SortFields.Contains(sort, StringComparer.OrdinalIgnoreCase))
                .WithMessage("SortBy must be one of: name, price, stock.");

            RuleFor(x => x.Filter.MinPrice).GreaterThanOrEqualTo(0m).When(x => x.Filter.MinPrice.HasValue);
            RuleFor(x => x.Filter.MaxPrice)
                .GreaterThanOrEqualTo(x => x.Filter.MinPrice!.Value)
                .When(x => x.Filter.MinPrice.HasValue && x.Filter.MaxPrice.HasValue)
                .WithMessage("MaxPrice must be greater than or equal to MinPrice.");
        });
    }
}
