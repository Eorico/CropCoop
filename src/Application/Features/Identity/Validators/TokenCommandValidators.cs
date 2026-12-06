using Application.Features.Identity.Commands.Logout;
using Application.Features.Identity.Commands.RefreshToken;
using FluentValidation;

namespace Application.Features.Identity.Validators;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(IdentityRules.MaxTokenLength);
}

public sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(IdentityRules.MaxTokenLength);
}
