using FluentValidation;

namespace ShopFlow.Application.Features.Orders;

internal sealed class PayOrderCommandValidator : AbstractValidator<PayOrderCommand>
{
    public PayOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();

        // Only checks "something was sent". Whether the provider exists is the gateway factory's decision.
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(30);
    }
}
