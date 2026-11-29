using FluentValidation;

namespace ShopFlow.Application.Features.Orders;

/// <summary>Input rules for placing an order, including rules for the nested item list and address (Handbook §12.5).</summary>
internal sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(x => x.Items)
            .NotNull().WithMessage("Items are required.")
            .Must(items => items is { Count: >= 1 and <= 50 })   // property pattern + relational patterns (Handbook §9.2)
            .WithMessage("An order must contain between 1 and 50 items.");

        // Run the per-item rules only when the list exists.
        When(x => x.Items is not null, () =>
        {
            // RuleForEach: the rules below run once per element; error keys look like "Items[2].Quantity".
            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.ProductId).NotEmpty().WithMessage("ProductId is required.");
                item.RuleFor(i => i.Quantity).InclusiveBetween(1, 100).WithMessage("Quantity must be between 1 and 100.");
            });

            // The same product twice would make two lines for one product. Reject it (clients should send one line with the total quantity).
            RuleFor(x => x.Items)
                .Must(items => items.Select(i => i.ProductId).Distinct().Count() == items.Count)
                .WithMessage("Each product may appear only once. Increase the quantity instead.");
        });

        RuleFor(x => x.ShippingAddress).NotNull().WithMessage("Shipping address is required.");

        When(x => x.ShippingAddress is not null, () =>
        {
            RuleFor(x => x.ShippingAddress.Line1).NotEmpty().MaximumLength(200);
            RuleFor(x => x.ShippingAddress.City).NotEmpty().MaximumLength(100);
            RuleFor(x => x.ShippingAddress.State).NotEmpty().MaximumLength(100);
            RuleFor(x => x.ShippingAddress.PostalCode).NotEmpty().MaximumLength(20);
            RuleFor(x => x.ShippingAddress.Country).NotEmpty().Length(2).WithMessage("Country must be a 2-letter ISO code, e.g. IN.");
        });

        // Optional field: validated only when the client sent one. Whether the code EXISTS is decided by the handler.
        RuleFor(x => x.DiscountCode).MaximumLength(30).When(x => x.DiscountCode is not null);
    }
}
