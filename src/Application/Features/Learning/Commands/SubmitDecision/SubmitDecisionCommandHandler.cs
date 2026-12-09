using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Learning.Common;
using Application.Features.Learning.DTOs;
using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Application.Features.Reporting.Common;
using MediatR;

namespace Application.Features.Learning.Commands.SubmitDecision;

public sealed class SubmitDecisionCommandHandler : IRequestHandler<SubmitDecisionCommand, Result<DecisionResultResponse>>
{
    private readonly IAttemptSessionRepository _attempts;
    private readonly IActivityCatalog _catalog;
    private readonly IPointsLedger _ledger;
    private readonly DecisionScorer _scorer;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;
    private readonly ProgressProjector? _projector;

    public SubmitDecisionCommandHandler(IAttemptSessionRepository attempts, IActivityCatalog catalog,
        IPointsLedger ledger, DecisionScorer scorer, ICurrentUser currentUser, TimeProvider time,
        ProgressProjector? projector = null)
    {
        _projector = projector;
        _attempts = attempts;
        _catalog = catalog;
        _ledger = ledger;
        _scorer = scorer;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<DecisionResultResponse>> Handle(SubmitDecisionCommand cmd, CancellationToken ct)
    {
        var attempt = await _attempts.GetByIdAsync(new AttemptId(cmd.AttemptId), ct);
        if (attempt is null || !attempt.IsOwnedBy(_currentUser.UserId!.Value)) return LearningErrors.AttemptNotFound;

        var activity = _catalog.Find(attempt.ActivityCode);
        if (activity is null) return LearningErrors.ActivityNotFound(attempt.ActivityCode);

        var decision = activity.FindDecision(cmd.DecisionPointId);
        if (decision is null) return LearningErrors.DecisionNotFound;

        // One answer per decision point. A retry gets the recorded result back, with the same points
        // (and any award lost before is completed now: the ledger pays each source once).
        if (attempt.ResponseTo(decision.Id) is { } recorded)
        {
            var (late, lateBonus, lateMedal) = await AwardAsync(attempt, activity, recorded, ct);
            return Result(attempt, activity, recorded, late, isReplay: true, lateBonus, lateMedal);
        }

        if (cmd.OptionIds.Any(id => !decision.HasOption(id))) return LearningErrors.InvalidChoice;

        var now = _time.GetUtcNow().UtcDateTime;
        var response = attempt.Answer(activity, decision.Id, new LearnerChoice(cmd.OptionIds), _scorer, now);
        await _attempts.UpdateAsync(attempt, ct);   // a parallel answer to the same attempt gets 409

        var (awarded, bonus, medal) = await AwardAsync(attempt, activity, response, ct);

        // A finished attempt updates the learner_progress projection (and the section report).
        if (attempt.IsCompleted && _projector is not null) await _projector.TryRefreshAsync(attempt.LearnerId, ct);
        return Result(attempt, activity, response, awarded, isReplay: false, bonus, medal);
    }

    private async Task<(int Awarded, int Bonus, int Medal)> AwardAsync(AttemptSession attempt, Activity activity,
        DecisionResponse response, CancellationToken ct)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var awarded = response.PointsEarned > 0 && await _ledger.AwardAsync(new PointAward(attempt.LearnerId,
            response.PointsEarned, LearningPoints.ForDecision(attempt.LearnerId, activity.Code, response.DecisionPointId),
            $"{activity.Title}: {response.DecisionPointId}", now, Origin(attempt)), ct)
            ? response.PointsEarned : 0;

        var bonus = attempt.IsCompleted && activity.CompletionBonus > 0 && await _ledger.AwardAsync(new PointAward(
            attempt.LearnerId, activity.CompletionBonus, LearningPoints.ForCompletion(attempt.LearnerId, activity.Code),
            $"{activity.Title}: completed", now, Origin(attempt)), ct)
            ? activity.CompletionBonus : 0;

        // A finished challenge pays its medal tiers (each tier once per learner per activity).
        var medalPoints = 0;
        if (attempt.ChallengeResultFor(activity) is { Medal: not ChallengeMedal.None } challenge)
            foreach (var (tier, points) in LearningPoints.MedalTiers.Where(t => t.Tier <= challenge.Medal))
                if (await _ledger.AwardAsync(new PointAward(attempt.LearnerId, points,
                        LearningPoints.ForMedalTier(attempt.LearnerId, activity.Code, tier),
                        $"{activity.Title}: {tier} challenge medal", now, Origin(attempt)), ct))
                    medalPoints += points;

        return (awarded, bonus, medalPoints);
    }

    private static string Origin(AttemptSession attempt) => $"attempt:{attempt.Id.Value}";

    private static DecisionResultResponse Result(AttemptSession attempt, Activity activity, DecisionResponse response,
        int awarded, bool isReplay, int bonus, int medalPoints) =>
        new(response.ToResponse(activity), awarded, isReplay, attempt.IsCompleted, bonus, attempt.Score, attempt.MaxScore,
            attempt.ToChallengeResponse(activity, medalPoints));
}
