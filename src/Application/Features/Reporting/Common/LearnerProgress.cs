using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;

namespace Application.Features.Reporting.Common;

// A learner's progress, projected from finished attempts, mission completions and badges.
// Generation counts those records; they only ever grow, so a higher generation is newer.
public sealed record LearnerProgress(
    LearnerId LearnerId,
    SectionId SectionId,
    string Name,
    long Generation,
    IReadOnlyList<ActivityProgress> Activities,
    IReadOnlyList<AttemptSummary> RecentAttempts,
    IReadOnlyList<CompletedMission> Missions,
    IReadOnlyList<EarnedBadge> Badges,
    DateTime? LastActiveAtUtc,
    DateTime UpdatedAtUtc)
{
    public const int RecentAttemptLimit = 20;

    public int AttemptsCompleted => Activities.Sum(a => a.Attempts);
    public int CorrectAnswers => Activities.Sum(a => a.CorrectAnswers);
    public int IncorrectAnswers => Activities.Sum(a => a.IncorrectAnswers);

    public int? AccuracyPercent => CorrectAnswers + IncorrectAnswers == 0
        ? null
        : (int)Math.Round(100.0 * CorrectAnswers / (CorrectAnswers + IncorrectAnswers));
}

public sealed record ActivityProgress(string Code, int Attempts, int BestScore, int LastScore, int MaxScore,
    int CorrectAnswers, int IncorrectAnswers, ChallengeMedal BestMedal, DateTime LastCompletedAtUtc);

public sealed record AttemptSummary(Guid AttemptId, string ActivityCode, AttemptMode Mode, int Score, int MaxScore,
    ChallengeMedal Medal, double? ElapsedSeconds, IReadOnlyList<AnswerOutcome> Answers, DateTime CompletedAtUtc);

public sealed record AnswerOutcome(string DecisionPointId, bool IsCorrect, int PointsEarned);

public sealed record CompletedMission(Guid MissionId, DateTime CompletedAtUtc, int PointsAwarded);

public sealed record EarnedBadge(string Code, DateTime EarnedAtUtc);
