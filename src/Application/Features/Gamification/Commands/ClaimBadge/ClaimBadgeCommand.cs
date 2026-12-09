using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Queries.GetBadges;
using Application.Features.Progression;
using Domain.Common;
using FluentValidation;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Application.Features.Reporting.Common;
using MediatR;

namespace Application.Features.Gamification.Commands.ClaimBadge;

public sealed record ClaimBadgeResponse(BadgeResponse Badge, int PointsAwarded, bool IsReplay);

// Claims a badge whose goals are met. Each badge is earned once: a retry returns it (IsReplay) and
// pays any points a cut-short earlier request missed, never twice.
public sealed record ClaimBadgeCommand(string BadgeCode) : IRequest<Result<ClaimBadgeResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class ClaimBadgeCommandHandler : IRequestHandler<ClaimBadgeCommand, Result<ClaimBadgeResponse>>
{
    private readonly IBadgeCatalog _badges;
    private readonly ILearnerBadgeRepository _owned;
    private readonly LearnerFactsService _facts;
    private readonly IPointsLedger _ledger;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;
    private readonly ProgressProjector? _projector;

    public ClaimBadgeCommandHandler(IBadgeCatalog badges, ILearnerBadgeRepository owned, LearnerFactsService facts,
        IPointsLedger ledger, IActivityCatalog activities, ICurrentUser currentUser, TimeProvider time,
        ProgressProjector? projector = null)
    {
        _projector = projector;
        _badges = badges;
        _owned = owned;
        _facts = facts;
        _ledger = ledger;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public static string PointsKey(Guid learnerId, string badgeCode) => $"badge:{learnerId}:{badgeCode}";

    public async Task<Result<ClaimBadgeResponse>> Handle(ClaimBadgeCommand cmd, CancellationToken ct)
    {
        var badge = _badges.Find(cmd.BadgeCode);
        if (badge is null) return Error.NotFound("Badge.NotFound", $"There is no badge called '{cmd.BadgeCode}'.");

        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var facts = await _facts.GatherAsync(learnerId, ct);
        var progress = badge.ProgressFor(facts, _facts.ActivityCodes);

        var owned = await _owned.GetAsync(learnerId, badge.Code, ct);
        var isReplay = owned is not null;
        if (owned is null)
        {
            if (!progress.All(p => p.IsDone))
                return Error.Conflict("Badge.NotEarned",
                    $"You have met {progress.Count(p => p.IsDone)} of {progress.Count} goals for {badge.Name}.");

            owned = new LearnerBadge(learnerId, badge.Code, _time.GetUtcNow().UtcDateTime);
            try
            {
                await _owned.AddAsync(owned, ct);
            }
            catch (UniqueConstraintViolationException)
            {
                owned = (await _owned.GetAsync(learnerId, badge.Code, ct))!;   // a parallel claim won
                isReplay = true;
            }
        }

        var awarded = badge.Points > 0 && await _ledger.AwardAsync(new PointAward(learnerId, badge.Points,
            PointsKey(learnerId.Value, badge.Code), $"Badge: {badge.Name}", owned.EarnedAtUtc), ct)
            ? badge.Points : 0;

        if (!isReplay && _projector is not null) await _projector.TryRefreshAsync(learnerId, ct);

        return new ClaimBadgeResponse(badge.ToResponse(progress, owned, _activities), awarded, isReplay);
    }
}

public sealed class ClaimBadgeCommandValidator : AbstractValidator<ClaimBadgeCommand>
{
    public ClaimBadgeCommandValidator() => RuleFor(x => x.BadgeCode).NotEmpty().MaximumLength(50);
}
