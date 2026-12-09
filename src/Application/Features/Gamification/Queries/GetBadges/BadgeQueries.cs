using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Progression;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Progression.Rules;
using Domain.Progression.ValueObjects;
using MediatR;

namespace Application.Features.Gamification.Queries.GetBadges;

// Status: Locked (goals not met yet), Earned (can claim now) or Claimed.
public sealed record BadgeResponse(string Code, string Name, string Description, int Points,
    IReadOnlyList<GoalProgressResponse> Goals, string Status, DateTime? ClaimedAtUtc);

public static class BadgeView
{
    // Badges count everything the learner has ever done.
    public static IReadOnlyList<GoalProgress> ProgressFor(this BadgeDefinition b, LearnerFacts facts, IReadOnlyCollection<string> codes) =>
        GoalEvaluator.MeasureAll(b.Goals, facts, DateTime.MinValue, codes);

    public static BadgeResponse ToResponse(this BadgeDefinition b, IReadOnlyList<GoalProgress> progress, LearnerBadge? owned,
        IActivityCatalog activities) => new(
        b.Code, b.Name, b.Description, b.Points, progress.Select(p => p.ToResponse(activities)).ToList(),
        owned is not null ? "Claimed" : progress.All(p => p.IsDone) ? "Earned" : "Locked", owned?.EarnedAtUtc);
}

public sealed record GetBadgesQuery : IRequest<IReadOnlyList<BadgeResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetBadgesQueryHandler : IRequestHandler<GetBadgesQuery, IReadOnlyList<BadgeResponse>>
{
    private readonly IBadgeCatalog _badges;
    private readonly ILearnerBadgeRepository _owned;
    private readonly LearnerFactsService _facts;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;

    public GetBadgesQueryHandler(IBadgeCatalog badges, ILearnerBadgeRepository owned, LearnerFactsService facts,
        IActivityCatalog activities, ICurrentUser currentUser)
    {
        _badges = badges;
        _owned = owned;
        _facts = facts;
        _activities = activities;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<BadgeResponse>> Handle(GetBadgesQuery query, CancellationToken ct)
    {
        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var facts = await _facts.GatherAsync(learnerId, ct);
        var owned = (await _owned.ListAsync(learnerId, ct)).ToDictionary(b => b.BadgeCode);
        return _badges.All
            .Select(b => b.ToResponse(b.ProgressFor(facts, _facts.ActivityCodes), owned.GetValueOrDefault(b.Code), _activities))
            .ToList();
    }
}
