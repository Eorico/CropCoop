namespace Application.Features.Reporting.Common;

// ---- Class report (section rollup) ----

// Rank: by points, ties share a rank. AccuracyPercent: correct answers / all answers (null if none yet).
public sealed record LearnerRowResponse(int Rank, Guid LearnerId, string Name, int Points, int Level, string LevelTitle,
    int ActivitiesCompleted, int AttemptsCompleted, int? AccuracyPercent, int MissionsCompleted, int Badges,
    DateTime? LastActiveAtUtc);

public sealed record ActivityRollupResponse(string Code, string Title, int LearnersCompleted, int? AverageBestPercent,
    int CorrectAnswers, int IncorrectAnswers);

public sealed record MissionRollupResponse(Guid Id, string Title, string Status, int CompletedCount);

public sealed record SectionReportResponse(Guid SectionId, string SectionName, int LearnerCount, double AveragePoints,
    int? AverageAccuracyPercent, IReadOnlyList<LearnerRowResponse> Learners, IReadOnlyList<ActivityRollupResponse> Activities,
    IReadOnlyList<MissionRollupResponse> Missions, DateTime GeneratedAtUtc);

// ---- One learner ----

public sealed record ActivityProgressResponse(string Code, string Title, int Attempts, int BestScore, int LastScore, int MaxScore,
    int CorrectAnswers, int IncorrectAnswers, string BestMedal, DateTime LastCompletedAtUtc);

public sealed record AnswerOutcomeResponse(string DecisionPointId, string Prompt, bool IsCorrect, int PointsEarned);

public sealed record AttemptSummaryResponse(Guid AttemptId, string ActivityCode, string Title, string Mode, int Score, int MaxScore,
    string Medal, double? ElapsedSeconds, IReadOnlyList<AnswerOutcomeResponse> Answers, DateTime CompletedAtUtc);

public sealed record LearnerMissionResponse(Guid Id, string Title, string Status, bool Completed, DateTime? CompletedAtUtc,
    int PointsAwarded);

public sealed record LearnerBadgeResponse(string Code, string Name, DateTime EarnedAtUtc);

public sealed record LearnerProgressResponse(Guid LearnerId, string Name, Guid SectionId, int Points, int Level, string LevelTitle,
    int AttemptsCompleted, int? AccuracyPercent, IReadOnlyList<ActivityProgressResponse> Activities,
    IReadOnlyList<AttemptSummaryResponse> RecentAttempts, IReadOnlyList<LearnerMissionResponse> Missions,
    IReadOnlyList<LearnerBadgeResponse> Badges, DateTime? LastActiveAtUtc);
