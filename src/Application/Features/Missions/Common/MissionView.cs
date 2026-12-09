using Application.Abstractions.Catalog;
using Application.Features.Missions.DTOs;
using Application.Features.Progression;
using Domain.Missions.Entities;
using Domain.Progression.Rules;
using Domain.Progression.ValueObjects;

namespace Application.Features.Missions.Common;

public static class MissionView
{
    public static string StatusAt(this Mission m, DateTime nowUtc) =>
        m.ClosedAtUtc is not null ? "Closed" : m.IsOpenAt(nowUtc) ? "Open" : "Expired";

    // Only work done since the mission was assigned counts toward it.
    public static IReadOnlyList<GoalProgress> ProgressFor(this Mission m, LearnerFacts facts, IReadOnlyCollection<string> codes) =>
        GoalEvaluator.MeasureAll(m.Goals, facts, m.AssignedAtUtc, codes);

    public static MissionResponse ToLearnerResponse(this Mission m, IReadOnlyList<GoalProgress> progress,
        MissionCompletion? completion, DateTime nowUtc, IActivityCatalog activities) => new(
        m.Id.Value, m.Title, m.Description, m.RewardPoints, m.AssignedAtUtc, m.DueAtUtc, m.StatusAt(nowUtc),
        progress.Select(p => p.ToResponse(activities)).ToList(), completion is not null, completion?.CompletedAtUtc,
        completion is null && m.IsOpenAt(nowUtc) && progress.All(p => p.IsDone));

    public static TeacherMissionResponse ToTeacherResponse(this Mission m, int completed, int learners, DateTime nowUtc,
        IActivityCatalog activities) => new(
        m.Id.Value, m.SectionId.Value, m.Title, m.Description, m.RewardPoints, m.AssignedAtUtc, m.DueAtUtc, m.ClosedAtUtc,
        m.StatusAt(nowUtc), m.Goals.Select(g => new TeacherGoalResponse(g.Kind.ToString(), g.Code, g.Count,
            GoalText.Describe(g, activities))).ToList(), completed, learners);
}
