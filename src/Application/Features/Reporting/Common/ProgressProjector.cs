using Application.Abstractions.Caching;
using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Application.Features.Reporting.Common;

// Rebuilds a learner's progress projection from the authoritative records and clears the cached
// report of their section. A rebuild is idempotent, so calling it again (or after a restart) is safe.
public sealed class ProgressProjector
{
    public static string SectionReportKey(Guid sectionId) => $"report:section:{sectionId}";

    private readonly ILearnerRepository _learners;
    private readonly IAttemptSessionRepository _attempts;
    private readonly IMissionCompletionRepository _completions;
    private readonly ILearnerBadgeRepository _badges;
    private readonly ILearnerProgressRepository _progress;
    private readonly IActivityCatalog _activities;
    private readonly ICacheService _cache;
    private readonly TimeProvider _time;
    private readonly ILogger<ProgressProjector> _logger;

    public ProgressProjector(ILearnerRepository learners, IAttemptSessionRepository attempts,
        IMissionCompletionRepository completions, ILearnerBadgeRepository badges, ILearnerProgressRepository progress,
        IActivityCatalog activities, ICacheService cache, TimeProvider time, ILogger<ProgressProjector> logger)
    {
        _learners = learners;
        _attempts = attempts;
        _completions = completions;
        _badges = badges;
        _progress = progress;
        _activities = activities;
        _cache = cache;
        _time = time;
        _logger = logger;
    }

    public async Task<LearnerProgress?> RefreshAsync(LearnerId learnerId, CancellationToken ct)
    {
        var learner = await _learners.GetByIdAsync(learnerId, ct);
        if (learner is null) return null;

        var attempts = await _attempts.ListCompletedAsync(learnerId, ct);
        var missions = await _completions.ListByLearnerAsync(learnerId, ct);
        var badges = await _badges.ListAsync(learnerId, ct);

        var summaries = attempts.Select(a =>
        {
            var activity = _activities.Find(a.ActivityCode);
            var challenge = activity is null ? null : a.ChallengeResultFor(activity);
            return new AttemptSummary(a.Id.Value, a.ActivityCode, a.Mode, a.Score, a.MaxScore,
                challenge?.Medal ?? ChallengeMedal.None, challenge?.Elapsed.TotalSeconds,
                a.Responses.Select(r => new AnswerOutcome(r.DecisionPointId, r.IsCorrect, r.PointsEarned)).ToList(),
                a.CompletedAtUtc!.Value);
        }).ToList();

        var perActivity = summaries.GroupBy(s => s.ActivityCode)
            .Select(g => new ActivityProgress(g.Key, g.Count(), g.Max(s => s.Score), g.OrderBy(s => s.CompletedAtUtc).Last().Score,
                g.Max(s => s.MaxScore), g.Sum(s => s.Answers.Count(x => x.IsCorrect)), g.Sum(s => s.Answers.Count(x => !x.IsCorrect)),
                g.Max(s => s.Medal), g.Max(s => s.CompletedAtUtc)))
            .OrderBy(a => a.Code)
            .ToList();

        var lastActive = summaries.Select(s => (DateTime?)s.CompletedAtUtc)
            .Concat(missions.Select(m => (DateTime?)m.CompletedAtUtc))
            .Concat(badges.Select(b => (DateTime?)b.EarnedAtUtc))
            .Max();

        var progress = new LearnerProgress(learner.Id, learner.SectionId, learner.Name,
            Generation: attempts.Count + missions.Count + badges.Count,
            perActivity,
            summaries.OrderByDescending(s => s.CompletedAtUtc).Take(LearnerProgress.RecentAttemptLimit).ToList(),
            missions.Select(m => new CompletedMission(m.MissionId.Value, m.CompletedAtUtc, m.PointsAwarded))
                .OrderBy(m => m.CompletedAtUtc).ToList(),
            badges.Select(b => new EarnedBadge(b.BadgeCode, b.EarnedAtUtc)).OrderBy(b => b.EarnedAtUtc).ToList(),
            lastActive,
            _time.GetUtcNow().UtcDateTime);

        await _progress.SaveAsync(progress, ct);
        await _cache.RemoveAsync(SectionReportKey(learner.SectionId.Value), ct);
        return progress;
    }

    // For learner-facing commands: their change is already saved, so a projection failure must not
    // fail the request. The teacher's learner view rebuilds on read, which repairs any gap.
    public async Task TryRefreshAsync(LearnerId learnerId, CancellationToken ct)
    {
        try
        {
            await RefreshAsync(learnerId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Could not refresh the progress projection for learner {LearnerId}", learnerId.Value);
        }
    }
}
