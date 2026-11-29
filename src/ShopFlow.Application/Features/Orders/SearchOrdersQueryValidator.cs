using FluentValidation;

namespace ShopFlow.Application.Features.Orders;

internal sealed class SearchOrdersQueryValidator : AbstractValidator<SearchOrdersQuery>
{
    public SearchOrdersQueryValidator()
    {
        RuleFor(x => x.Criteria).NotNull();

        When(x => x.Criteria is not null, () =>
        {
            RuleFor(x => x.Criteria.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.Criteria.PageSize).InclusiveBetween(1, 100);

            // Range sanity: "from" must not be after "to".
            RuleFor(x => x.Criteria.ToUtc)
                .GreaterThanOrEqualTo(x => x.Criteria.FromUtc!.Value)
                .When(x => x.Criteria.FromUtc.HasValue && x.Criteria.ToUtc.HasValue)
                .WithMessage("ToUtc must be on or after FromUtc.");

            RuleFor(x => x.Criteria.Status).MaximumLength(30);
            RuleFor(x => x.Criteria.Region).MaximumLength(30);
        });
    }
}
