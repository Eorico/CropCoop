namespace Domain.Learning.ValueObjects;

// A learner's recorded answer to one decision point. Points are worked out by the server.
public sealed record DecisionResponse(
    string DecisionPointId, IReadOnlyList<string> OptionIds, bool IsCorrect, double Credit,
    int PointsEarned, string Feedback, TimeSpan Elapsed, DateTime AnsweredAtUtc);
