using Application.Features.Identity.Commands.RegisterTeacher;
using FluentValidation;

namespace Application.Features.Identity.Validators;

public sealed class RegisterTeacherCommandValidator : AbstractValidator<RegisterTeacherCommand>
{
    public RegisterTeacherCommandValidator()
    {
        RuleFor(x => x.Name).ValidName();
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).ValidNewPassword();
        RuleFor(x => x.InviteCode).NotEmpty().MaximumLength(IdentityRules.MaxTokenLength);
    }
}
