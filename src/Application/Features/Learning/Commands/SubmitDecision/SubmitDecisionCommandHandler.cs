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

    public SubmitDecisionCommandHandler(IAttemptSessionRepository attempts, IActivityCatalog catalog,
        IPointsLedger ledger, DecisionScorer scorer, ICurrentUser currentUser, TimeProvider time)
    {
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
            var (late, lateBonus) = await AwardAsync(attempt, activity, recorded, ct);
            return Result(attempt, activity, recorded, late, isReplay: true, lateBonus);
        }

        if (cmd.OptionIds.Any(id => !decision.HasOption(id))) return LearningErrors.InvalidChoice;

        var now = _time.GetUtcNow().UtcDateTime;
        var response = attempt.Answer(activity, decision.Id, new LearnerChoice(cmd.OptionIds), _scorer, now);
        await _attempts.UpdateAsync(attempt, ct);   // a parallel answer to the same attempt gets 409

        var (awarded, bonus) = await AwardAsync(attempt, activity, response, ct);
        return Result(attempt, activity, response, awarded, isReplay: false, bonus);
    }

    private async Task<(int Awarded, int Bonus)> AwardAsync(AttemptSession attempt, Activity activity,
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

        return (awarded, bonus);
    }

    private static string Origin(AttemptSession attempt) => $"attempt:{attempt.Id.Value}";

    private static DecisionResultResponse Result(AttemptSession attempt, Activity activity, DecisionResponse response,
        int awarded, bool isReplay, int bonus) =>
        new(response.ToResponse(activity), awarded, isReplay, attempt.IsCompleted, bonus, attempt.Score, attempt.MaxScore);
}
