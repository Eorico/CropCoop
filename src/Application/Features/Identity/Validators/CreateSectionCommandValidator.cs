using Application.Features.Identity.Commands.CreateSection;
using Domain.Identity.Entities;
using FluentValidation;

namespace Application.Features.Identity.Validators;

public sealed class CreateSectionCommandValidator : AbstractValidator<CreateSectionCommand>
{
    public CreateSectionCommandValidator() =>
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Section.MaxNameLength);
}
