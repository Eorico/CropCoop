using Application.Features.Identity.Commands.Login;
using FluentValidation;

namespace Application.Features.Identity.Validators;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(IdentityRules.MaxEmailLength);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(IdentityRules.MaxPasswordLength);
    }
}
