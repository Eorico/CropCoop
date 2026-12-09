using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;

namespace Application.Features.Learning.DTOs;

public static class LearningMapping
{
    public static ActivitySummaryResponse ToSummary(this Activity a) => new(
        a.Code, a.Title, a.Competency, a.Description, a.DecisionPoints.Count, a.MaxPoints, a.CompletionBonus, a.RequiredLevel);

    public static ActivityResponse ToResponse(this Activity a) => new(
        a.Code, a.Version, a.Title, a.Competency, a.Description,
        a.DecisionPoints.Select(d => new DecisionPointResponse(
            d.Id, d.Prompt, d.Kind.ToString(),
            d.Options.Select(o => new OptionResponse(o.Id, o.Text)).ToList(),
            d.Points, d.TimeLimit?.TotalSeconds)).ToList(),
        a.MaxPoints, a.CompletionBonus, a.RequiredLevel);

    // The answer key is shown only for decisions the learner has already answered.
    public static AnswerResponse ToResponse(this DecisionResponse r, Activity a) => new(
        r.DecisionPointId, r.OptionIds, r.IsCorrect, r.PointsEarned, r.Feedback,
        a.FindDecision(r.DecisionPointId)?.AnswerKey ?? Array.Empty<string>(),
        r.Elapsed.TotalSeconds, r.AnsweredAtUtc);

    public static AttemptResponse ToResponse(this AttemptSession s, Activity a, int challengeBonus = 0) => new(
        s.Id.Value, s.ActivityCode, s.IsCompleted ? "Completed" : "InProgress", s.StartedAtUtc, s.CompletedAtUtc,
        s.Score, s.MaxScore, a.ToResponse(), s.Responses.Select(r => r.ToResponse(a)).ToList(),
        s.Mode.ToString(), s.ToChallengeResponse(a, challengeBonus));

    public static ChallengeResponse? ToChallengeResponse(this AttemptSession s, Activity a, int bonus = 0)
    {
        if (s.Mode != AttemptMode.Challenge) return null;
        var t = a.ChallengeTargets;
        var result = s.ChallengeResultFor(a);
        return new ChallengeResponse(t.Gold.TotalSeconds, t.Silver.TotalSeconds, t.Bronze.TotalSeconds,
            result?.Medal.ToString(), result?.Elapsed.TotalSeconds, bonus);
    }
}
