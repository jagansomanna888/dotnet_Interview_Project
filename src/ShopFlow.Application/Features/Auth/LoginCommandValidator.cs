using FluentValidation;

namespace ShopFlow.Application.Features.Auth;

/// <summary>
/// Login only checks that both fields are present. We deliberately do NOT apply the password-strength rules here:
/// telling an attacker "your guess is too short" helps them, and old accounts may predate today's rules.
/// </summary>
internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Password is required.");
    }
}
