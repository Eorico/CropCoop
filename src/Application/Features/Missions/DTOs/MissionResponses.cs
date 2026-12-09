using Application.Features.Progression;

namespace Application.Features.Missions.DTOs;

public sealed record GoalRequest(string Kind, string? Code, int Count);

// Status: Open, Closed (by the teacher) or Expired (past due).
public sealed record MissionResponse(Guid Id, string Title, string Description, int RewardPoints, DateTime AssignedAtUtc,
    DateTime? DueAtUtc, string Status, IReadOnlyList<GoalProgressResponse> Goals, bool Completed, DateTime? CompletedAtUtc,
    bool CanComplete);

// PointsAwarded: the mission's points, now on the balance. A retry (IsReplay) reports the same
// points again; the ledger never pays them twice.
public sealed record CompleteMissionResponse(MissionResponse Mission, int PointsAwarded, bool IsReplay);

public sealed record TeacherGoalResponse(string Kind, string? Code, int Count, string Description);

public sealed record TeacherMissionResponse(Guid Id, Guid SectionId, string Title, string Description, int RewardPoints,
    DateTime AssignedAtUtc, DateTime? DueAtUtc, DateTime? ClosedAtUtc, string Status, IReadOnlyList<TeacherGoalResponse> Goals,
    int CompletedCount, int LearnerCount);
