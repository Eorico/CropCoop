using Application.Features.Gamification.Commands.ClaimReward;
using Application.Features.Gamification.Queries.GetPointsHistory;
using FluentValidation;

namespace Application.Features.Gamification.Validators;

public sealed class ClaimRewardCommandValidator : AbstractValidator<ClaimRewardCommand>
{
    public ClaimRewardCommandValidator() => RuleFor(x => x.RewardCode).NotEmpty().MaximumLength(50);
}

public sealed class GetPointsHistoryQueryValidator : AbstractValidator<GetPointsHistoryQuery>
{
    public GetPointsHistoryQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
