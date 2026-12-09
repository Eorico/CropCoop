using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Identity.Common;
using Application.Features.Missions.Common;
using Application.Features.Missions.DTOs;
using Application.Features.Progression;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Missions.Queries;

// A teacher's missions for one of their sections, with how many learners completed each.
public sealed record GetSectionMissionsQuery(Guid SectionId)
    : IRequest<Result<IReadOnlyList<TeacherMissionResponse>>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}

public sealed class GetSectionMissionsQueryHandler
    : IRequestHandler<GetSectionMissionsQuery, Result<IReadOnlyList<TeacherMissionResponse>>>
{
    private readonly ISectionRepository _sections;
    private readonly ILearnerRepository _learners;
    private readonly IMissionRepository _missions;
    private readonly IMissionCompletionRepository _completions;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetSectionMissionsQueryHandler(ISectionRepository sections, ILearnerRepository learners, IMissionRepository missions,
        IMissionCompletionRepository completions, IActivityCatalog activities, ICurrentUser currentUser, TimeProvider time)
    {
        _sections = sections;
        _learners = learners;
        _missions = missions;
        _completions = completions;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<IReadOnlyList<TeacherMissionResponse>>> Handle(GetSectionMissionsQuery query, CancellationToken ct)
    {
        var section = await _sections.GetByIdAsync(new SectionId(query.SectionId), ct);
        if (section is null || !section.IsOwnedBy(_currentUser.UserId!.Value)) return IdentityErrors.SectionNotFound;

        var learners = (await _learners.ListBySectionAsync(section.Id, ct)).Count;
        var now = _time.GetUtcNow().UtcDateTime;
        var result = new List<TeacherMissionResponse>();
        foreach (var m in await _missions.ListBySectionAsync(section.Id, ct))
            result.Add(m.ToTeacherResponse((await _completions.ListByMissionAsync(m.Id, ct)).Count, learners, now, _activities));
        return result;
    }
}

// The missions assigned to the learner's section, newest first, with their progress on each.
public sealed record GetMyMissionsQuery : IRequest<Result<IReadOnlyList<MissionResponse>>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetMyMissionsQueryHandler : IRequestHandler<GetMyMissionsQuery, Result<IReadOnlyList<MissionResponse>>>
{
    private readonly ILearnerRepository _learners;
    private readonly IMissionRepository _missions;
    private readonly IMissionCompletionRepository _completions;
    private readonly LearnerFactsService _facts;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetMyMissionsQueryHandler(ILearnerRepository learners, IMissionRepository missions,
        IMissionCompletionRepository completions, LearnerFactsService facts, IActivityCatalog activities,
        ICurrentUser currentUser, TimeProvider time)
    {
        _learners = learners;
        _missions = missions;
        _completions = completions;
        _facts = facts;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<IReadOnlyList<MissionResponse>>> Handle(GetMyMissionsQuery query, CancellationToken ct)
    {
        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var learner = await _learners.GetByIdAsync(learnerId, ct);
        if (learner is null) return MissionErrors.NotFound;

        var missions = await _missions.ListBySectionAsync(learner.SectionId, ct);
        if (missions.Count == 0) return Result.Success<IReadOnlyList<MissionResponse>>(Array.Empty<MissionResponse>());

        var facts = await _facts.GatherAsync(learnerId, ct);
        var done = (await _completions.ListByLearnerAsync(learnerId, ct)).ToDictionary(c => c.MissionId);
        var now = _time.GetUtcNow().UtcDateTime;
        IReadOnlyList<MissionResponse> result = missions
            .Select(m => m.ToLearnerResponse(m.ProgressFor(facts, _facts.ActivityCodes), done.GetValueOrDefault(m.Id), now, _activities))
            .ToList();
        return Result.Success(result);
    }
}
