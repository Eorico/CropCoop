using Application.Features.Missions.Commands;
using Domain.Missions.Entities;
using Domain.Progression.ValueObjects;
using FluentValidation;

namespace Application.Features.Missions.Validators;

public sealed class AssignMissionCommandValidator : AbstractValidator<AssignMissionCommand>
{
    public AssignMissionCommandValidator()
    {
        RuleFor(x => x.SectionId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().Length(3, Mission.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(Mission.MaxDescriptionLength);
        RuleFor(x => x.Goals).NotNull().Must(g => g is { Count: >= 1 and <= Mission.MaxGoals })
            .WithMessage($"A mission needs 1 to {Mission.MaxGoals} goals.");
        RuleForEach(x => x.Goals).ChildRules(g =>
        {
            g.RuleFor(x => x.Kind).NotEmpty().MaximumLength(40);
            g.RuleFor(x => x.Code).MaximumLength(50);
            g.RuleFor(x => x.Count).InclusiveBetween(1, Goal.MaxCount);
        });
        RuleFor(x => x.RewardPoints).InclusiveBetween(0, Mission.MaxRewardPoints);
    }
}

public sealed class CompleteMissionCommandValidator : AbstractValidator<CompleteMissionCommand>
{
    public CompleteMissionCommandValidator() => RuleFor(x => x.MissionId).NotEmpty();
}

public sealed class CloseMissionCommandValidator : AbstractValidator<CloseMissionCommand>
{
    public CloseMissionCommandValidator() => RuleFor(x => x.MissionId).NotEmpty();
}
