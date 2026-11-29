using FluentValidation;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Input rules for registration, written as a fluent chain (Handbook §12.5). They check the SHAPE of the data
/// without touching the database; the ValidationBehaviour runs them before the handler.
/// </summary>
internal sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    private static readonly string[] AllowedRegions = ["North", "South", "East", "West"];   // collection expression (Handbook §9.6)

    public RegisterUserCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256)
            .EmailAddress().WithMessage("Email is not a valid address.");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .Length(2, 100).WithMessage("Full name must be between 2 and 100 characters.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(128)   // very long passwords can be abused to make the hasher burn CPU
            .Matches("[A-Z]").WithMessage("Password must contain an upper-case letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lower-case letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain a special character.");

        RuleFor(x => x.Region)
            .NotEmpty().WithMessage("Region is required.")
            .Must(region => AllowedRegions.Contains(region))
            .WithMessage($"Region must be one of: {string.Join(", ", AllowedRegions)}.");
    }
}
