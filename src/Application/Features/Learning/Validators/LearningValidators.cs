using Application.Features.Learning.Commands.StartAttempt;
using Application.Features.Learning.Commands.SubmitDecision;
using Application.Features.Learning.Queries.GetAttempt;
using FluentValidation;

namespace Application.Features.Learning.Validators;

public sealed class StartAttemptCommandValidator : AbstractValidator<StartAttemptCommand>
{
    public StartAttemptCommandValidator() => RuleFor(x => x.ActivityCode).NotEmpty().MaximumLength(80);
}

public sealed class SubmitDecisionCommandValidator : AbstractValidator<SubmitDecisionCommand>
{
    public SubmitDecisionCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.DecisionPointId).NotEmpty().MaximumLength(80);
        RuleFor(x => x.OptionIds).NotNull().NotEmpty()
            .Must(ids => ids.Count <= 20).WithMessage("Too many options picked.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Each option can be picked only once.");
        RuleForEach(x => x.OptionIds).NotEmpty().MaximumLength(40);
    }
}

public sealed class GetAttemptQueryValidator : AbstractValidator<GetAttemptQuery>
{
    public GetAttemptQueryValidator() => RuleFor(x => x.AttemptId).NotEmpty();
}
