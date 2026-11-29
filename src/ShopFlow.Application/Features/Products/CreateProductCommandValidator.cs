using System.Text.RegularExpressions;
using FluentValidation;

namespace ShopFlow.Application.Features.Products;

/// <summary>Input rules for creating a product (Handbook §12.5).</summary>
/// <remarks>
/// <c>partial</c> + <c>[GeneratedRegex]</c>: the C# compiler writes the regular-expression code at BUILD time,
/// which is faster at runtime than <c>new Regex(...)</c> and AOT-friendly (source generators, Handbook §10.1, §10.7).
/// </remarks>
internal sealed partial class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    // 3–30 letters, digits or hyphens. IgnoreCase because the entity upper-cases the SKU anyway.
    [GeneratedRegex("^[A-Z0-9-]{3,30}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SkuPattern();

    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);

        RuleFor(x => x.Sku)
            .NotEmpty()
            .Must(sku => SkuPattern().IsMatch(sku))
            .WithMessage("SKU must be 3-30 characters: letters, digits or hyphens.");

        RuleFor(x => x.Category).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Price).GreaterThan(0m).WithMessage("Price must be greater than zero.");

        RuleFor(x => x.Currency).NotEmpty().Length(3).WithMessage("Currency must be a 3-letter ISO code, e.g. INR.");

        RuleFor(x => x.InitialStock).GreaterThanOrEqualTo(0).WithMessage("Initial stock cannot be negative.");

        RuleFor(x => x.Description).MaximumLength(2000);   // null is accepted by MaximumLength
    }
}
