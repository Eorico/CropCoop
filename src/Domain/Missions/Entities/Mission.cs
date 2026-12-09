using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Missions.Events;
using Domain.Missions.ValueObjects;
using Domain.Progression.ValueObjects;

namespace Domain.Missions.Entities;

// A set of goals a teacher assigns to one of their sections. Only work done after it is assigned
// counts. Each learner can complete it once, for RewardPoints. Closing it stops new completions.
public sealed class Mission : AggregateRoot<MissionId>
{
    public const int MaxGoals = 5;
    public const int MaxRewardPoints = 50;
    public const int MaxTitleLength = 80;
    public const int MaxDescriptionLength = 500;

    private readonly List<Goal> _goals = new();

    public SectionId SectionId { get; private set; }
    public TeacherId TeacherId { get; private set; }
    public string Title { get; private set; } = default!;
    public string Description { get; private set; } = default!;
    public int RewardPoints { get; private set; }
    public DateTime AssignedAtUtc { get; private set; }
    public DateTime? DueAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public IReadOnlyList<Goal> Goals => _goals.AsReadOnly();

    private Mission() { }

    public static Mission Assign(SectionId sectionId, TeacherId teacherId, string title, string? description,
        IReadOnlyList<Goal> goals, int rewardPoints, DateTime? dueAtUtc, DateTime nowUtc)
    {
        title = title?.Trim() ?? "";
        description = description?.Trim() ?? "";
        if (title.Length is < 3 or > MaxTitleLength) throw new DomainException($"A mission title must be 3 to {MaxTitleLength} characters.");
        if (description.Length > MaxDescriptionLength) throw new DomainException($"A mission description can be at most {MaxDescriptionLength} characters.");
        if (goals.Count is < 1 or > MaxGoals) throw new DomainException($"A mission needs 1 to {MaxGoals} goals.");
        if (goals.Distinct().Count() != goals.Count) throw new DomainException("A mission lists each goal once.");
        if (rewardPoints is < 0 or > MaxRewardPoints) throw new DomainException($"Mission points must be 0 to {MaxRewardPoints}.");
        if (dueAtUtc is { } due && due <= nowUtc) throw new DomainException("A due date must be in the future.");

        var mission = new Mission
        {
            Id = MissionId.New(), SectionId = sectionId, TeacherId = teacherId, Title = title, Description = description,
            RewardPoints = rewardPoints, AssignedAtUtc = nowUtc, DueAtUtc = dueAtUtc
        };
        mission._goals.AddRange(goals);
        mission.Raise(new MissionAssigned(mission.Id, sectionId));
        return mission;
    }

    public static Mission FromPersistence(MissionId id, SectionId sectionId, TeacherId teacherId, string title,
        string description, IEnumerable<Goal> goals, int rewardPoints, DateTime assignedAtUtc, DateTime? dueAtUtc,
        DateTime? closedAtUtc, long version)
    {
        var mission = new Mission
        {
            Id = id, SectionId = sectionId, TeacherId = teacherId, Title = title, Description = description,
            RewardPoints = rewardPoints, AssignedAtUtc = assignedAtUtc, DueAtUtc = dueAtUtc, ClosedAtUtc = closedAtUtc
        };
        mission._goals.AddRange(goals);
        mission.RestoreVersion(version);
        return mission;
    }

    public bool IsOpenAt(DateTime nowUtc) => ClosedAtUtc is null && (DueAtUtc is null || nowUtc <= DueAtUtc);

    public void Close(DateTime nowUtc)
    {
        if (ClosedAtUtc is not null) throw new DomainException("This mission is already closed.");
        ClosedAtUtc = nowUtc;
    }
}

// A learner's completion of a mission (one per learner per mission; the store enforces it).
public sealed record MissionCompletion(MissionId MissionId, LearnerId LearnerId, DateTime CompletedAtUtc, int PointsAwarded);
