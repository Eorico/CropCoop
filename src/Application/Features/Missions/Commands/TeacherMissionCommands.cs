using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Identity.Common;
using Application.Features.Missions.Common;
using Application.Features.Missions.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Missions.Entities;
using Domain.Missions.ValueObjects;
using Domain.Progression.ValueObjects;
using MediatR;

namespace Application.Features.Missions.Commands;

// A teacher assigns a mission to one of their own sections. Work done before now doesn't count.
public sealed record AssignMissionCommand(Guid SectionId, string Title, string? Description, IReadOnlyList<GoalRequest> Goals,
    int RewardPoints, DateTime? DueAtUtc) : IRequest<Result<TeacherMissionResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}

public sealed class AssignMissionCommandHandler : IRequestHandler<AssignMissionCommand, Result<TeacherMissionResponse>>
{
    private readonly ISectionRepository _sections;
    private readonly ILearnerRepository _learners;
    private readonly IMissionRepository _missions;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public AssignMissionCommandHandler(ISectionRepository sections, ILearnerRepository learners, IMissionRepository missions,
        IActivityCatalog activities, ICurrentUser currentUser, TimeProvider time)
    {
        _sections = sections;
        _learners = learners;
        _missions = missions;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<TeacherMissionResponse>> Handle(AssignMissionCommand cmd, CancellationToken ct)
    {
        var teacherId = _currentUser.UserId!.Value;
        var section = await _sections.GetByIdAsync(new SectionId(cmd.SectionId), ct);
        if (section is null || !section.IsOwnedBy(teacherId)) return IdentityErrors.SectionNotFound;

        var goals = new List<Goal>();
        foreach (var g in cmd.Goals)
        {
            var goal = ToGoal(g);
            if (goal.IsFailure) return goal.Error;
            goals.Add(goal.Value);
        }

        var now = _time.GetUtcNow().UtcDateTime;
        var mission = Mission.Assign(section.Id, new TeacherId(teacherId), cmd.Title, cmd.Description, goals,
            cmd.RewardPoints, cmd.DueAtUtc?.ToUniversalTime(), now);
        await _missions.AddAsync(mission, ct);

        var learners = (await _learners.ListBySectionAsync(section.Id, ct)).Count;
        return mission.ToTeacherResponse(0, learners, now, _activities);
    }

    // Goals must name things that exist, so a mission can't be impossible by a typo.
    private Result<Goal> ToGoal(GoalRequest g)
    {
        if (!Enum.TryParse<GoalKind>(g.Kind, true, out var kind) || !Enum.IsDefined(kind))
            return MissionErrors.InvalidGoal($"Unknown goal kind '{g.Kind}'. Use one of: {string.Join(", ", Enum.GetNames<GoalKind>())}.");
        var code = string.IsNullOrWhiteSpace(g.Code) ? null : g.Code.Trim();

        if (kind is GoalKind.CompleteActivity or GoalKind.PerfectActivity && code is not null && _activities.Find(code) is null)
            return MissionErrors.InvalidGoal($"There is no activity called '{code}'.");
        if (kind == GoalKind.CompleteActivityGroup &&
            (code is null || !_activities.All.Any(a => a.Code.StartsWith(code, StringComparison.OrdinalIgnoreCase))))
            return MissionErrors.InvalidGoal($"No activity code starts with '{code}'.");
        if (kind is GoalKind.ReachLevel or GoalKind.CompleteMissions)
            return MissionErrors.InvalidGoal($"{kind} goals are for badges, not missions.");

        try { return new Goal(kind, code, g.Count); }
        catch (DomainException ex) { return MissionErrors.InvalidGoal(ex.Message); }
    }
}

public sealed record CloseMissionCommand(Guid MissionId) : IRequest<Result<TeacherMissionResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}

public sealed class CloseMissionCommandHandler : IRequestHandler<CloseMissionCommand, Result<TeacherMissionResponse>>
{
    private readonly IMissionRepository _missions;
    private readonly IMissionCompletionRepository _completions;
    private readonly ILearnerRepository _learners;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public CloseMissionCommandHandler(IMissionRepository missions, IMissionCompletionRepository completions,
        ILearnerRepository learners, IActivityCatalog activities, ICurrentUser currentUser, TimeProvider time)
    {
        _missions = missions;
        _completions = completions;
        _learners = learners;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<TeacherMissionResponse>> Handle(CloseMissionCommand cmd, CancellationToken ct)
    {
        var mission = await _missions.GetByIdAsync(new MissionId(cmd.MissionId), ct);
        if (mission is null || mission.TeacherId.Value != _currentUser.UserId!.Value) return MissionErrors.NotFound;
        if (mission.ClosedAtUtc is not null) return MissionErrors.AlreadyClosed;

        var now = _time.GetUtcNow().UtcDateTime;
        mission.Close(now);
        await _missions.UpdateAsync(mission, ct);

        var completed = (await _completions.ListByMissionAsync(mission.Id, ct)).Count;
        var learners = (await _learners.ListBySectionAsync(mission.SectionId, ct)).Count;
        return mission.ToTeacherResponse(completed, learners, now, _activities);
    }
}
