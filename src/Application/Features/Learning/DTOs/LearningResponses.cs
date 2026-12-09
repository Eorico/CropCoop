namespace Application.Features.Learning.DTOs;

public sealed record ActivitySummaryResponse(
    string Code, string Title, string Competency, string Description, int DecisionCount, int MaxPoints, int CompletionBonus,
    int RequiredLevel);

public sealed record OptionResponse(string Id, string Text);

// A decision point as the client sees it: no answer key, no feedback.
public sealed record DecisionPointResponse(
    string Id, string Prompt, string Kind, IReadOnlyList<OptionResponse> Options, int Points, double? TimeLimitSeconds);

public sealed record ActivityResponse(
    string Code, int Version, string Title, string Competency, string Description,
    IReadOnlyList<DecisionPointResponse> DecisionPoints, int MaxPoints, int CompletionBonus, int RequiredLevel);

public sealed record AnswerResponse(
    string DecisionPointId, IReadOnlyList<string> OptionIds, bool IsCorrect, int PointsEarned,
    string Feedback, IReadOnlyList<string> CorrectOptionIds, double ElapsedSeconds, DateTime AnsweredAtUtc);

public sealed record AttemptResponse(
    Guid Id, string ActivityCode, string Status, DateTime StartedAtUtc, DateTime? CompletedAtUtc,
    int Score, int MaxScore, ActivityResponse Activity, IReadOnlyList<AnswerResponse> Answers,
    string Mode = "Practice", ChallengeResponse? Challenge = null);

// Medal times (seconds) and, once a challenge is finished, its result. BonusAwarded is what the
// medal added to the balance now (medal tiers already earned on this activity pay nothing again).
public sealed record ChallengeResponse(double GoldSeconds, double SilverSeconds, double BronzeSeconds,
    string? Medal, double? ElapsedSeconds, int BonusAwarded);

// The immediate result of one decision. PointsAwarded is what this answer added to the balance
// (0 if the learner already earned those points in an earlier attempt). IsReplay means the answer
// was already on record and this is a retry: nothing new was paid.
public sealed record DecisionResultResponse(
    AnswerResponse Answer, int PointsAwarded, bool IsReplay,
    bool AttemptCompleted, int CompletionBonusAwarded, int Score, int MaxScore, ChallengeResponse? Challenge = null);
