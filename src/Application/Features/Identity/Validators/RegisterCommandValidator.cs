using Application.Features.Identity.Commands.Register;
using FluentValidation;

namespace Application.Features.Identity.Validators;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Name).ValidName();
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).ValidNewPassword();
        RuleFor(x => x.SectionCode).ValidJoinCode();
    }
}
