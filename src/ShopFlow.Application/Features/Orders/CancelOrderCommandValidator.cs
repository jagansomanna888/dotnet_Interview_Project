using FluentValidation;

namespace ShopFlow.Application.Features.Orders;

internal sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();

        // A cancellation reason is stored for support staff; require something meaningful but cap the size.
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("A cancellation reason is required.")
            .Length(5, 500).WithMessage("Reason must be between 5 and 500 characters.");
    }
}
