using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;

namespace Application.Features.Learning.DTOs;

public static class LearningMapping
{
    public static ActivitySummaryResponse ToSummary(this Activity a) => new(
        a.Code, a.Title, a.Competency, a.Description, a.DecisionPoints.Count, a.MaxPoints, a.CompletionBonus);

    public static ActivityResponse ToResponse(this Activity a) => new(
        a.Code, a.Version, a.Title, a.Competency, a.Description,
        a.DecisionPoints.Select(d => new DecisionPointResponse(
            d.Id, d.Prompt, d.Kind.ToString(),
            d.Options.Select(o => new OptionResponse(o.Id, o.Text)).ToList(),
            d.Points, d.TimeLimit?.TotalSeconds)).ToList(),
        a.MaxPoints, a.CompletionBonus);

    // The answer key is shown only for decisions the learner has already answered.
    public static AnswerResponse ToResponse(this DecisionResponse r, Activity a) => new(
        r.DecisionPointId, r.OptionIds, r.IsCorrect, r.PointsEarned, r.Feedback,
        a.FindDecision(r.DecisionPointId)?.AnswerKey ?? Array.Empty<string>(),
        r.Elapsed.TotalSeconds, r.AnsweredAtUtc);

    public static AttemptResponse ToResponse(this AttemptSession s, Activity a) => new(
        s.Id.Value, s.ActivityCode, s.IsCompleted ? "Completed" : "InProgress", s.StartedAtUtc, s.CompletedAtUtc,
        s.Score, s.MaxScore, a.ToResponse(), s.Responses.Select(r => r.ToResponse(a)).ToList());
}
