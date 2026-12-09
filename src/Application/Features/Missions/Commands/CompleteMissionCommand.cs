using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Missions.Common;
using Application.Features.Missions.DTOs;
using Application.Features.Progression;
using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Missions.Entities;
using Domain.Missions.ValueObjects;
using Application.Features.Reporting.Common;
using MediatR;

namespace Application.Features.Missions.Commands;

// Hands in a mission once every goal is met (checked on the server from the learner's records).
// A mission is completed once per learner: a retry returns the completion (IsReplay) and pays any
// points a cut-short earlier request missed, never twice (the ledger pays each source once).
public sealed record CompleteMissionCommand(Guid MissionId) : IRequest<Result<CompleteMissionResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class CompleteMissionCommandHandler : IRequestHandler<CompleteMissionCommand, Result<CompleteMissionResponse>>
{
    private readonly ILearnerRepository _learners;
    private readonly IMissionRepository _missions;
    private readonly IMissionCompletionRepository _completions;
    private readonly LearnerFactsService _facts;
    private readonly IPointsLedger _ledger;
    private readonly IActivityCatalog _activities;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;
    private readonly ProgressProjector? _projector;

    public CompleteMissionCommandHandler(ILearnerRepository learners, IMissionRepository missions,
        IMissionCompletionRepository completions, LearnerFactsService facts, IPointsLedger ledger,
        IActivityCatalog activities, ICurrentUser currentUser, TimeProvider time, ProgressProjector? projector = null)
    {
        _projector = projector;
        _learners = learners;
        _missions = missions;
        _completions = completions;
        _facts = facts;
        _ledger = ledger;
        _activities = activities;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<CompleteMissionResponse>> Handle(CompleteMissionCommand cmd, CancellationToken ct)
    {
        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var learner = await _learners.GetByIdAsync(learnerId, ct);
        var mission = await _missions.GetByIdAsync(new MissionId(cmd.MissionId), ct);
        if (learner is null || mission is null || mission.SectionId != learner.SectionId) return MissionErrors.NotFound;

        var now = _time.GetUtcNow().UtcDateTime;
        var facts = await _facts.GatherAsync(learnerId, ct);
        var progress = mission.ProgressFor(facts, _facts.ActivityCodes);

        var completion = await _completions.GetAsync(mission.Id, learnerId, ct);
        var isReplay = completion is not null;
        if (completion is null)
        {
            if (!mission.IsOpenAt(now)) return MissionErrors.Closed;
            if (!progress.All(p => p.IsDone)) return MissionErrors.NotComplete(progress.Count(p => p.IsDone), progress.Count);

            completion = new MissionCompletion(mission.Id, learnerId, now, mission.RewardPoints);
            try
            {
                await _completions.AddAsync(completion, ct);
            }
            catch (UniqueConstraintViolationException)
            {
                completion = (await _completions.GetAsync(mission.Id, learnerId, ct))!;   // a parallel request won
                isReplay = true;
            }
        }

        var awarded = completion.PointsAwarded > 0 && await _ledger.AwardAsync(new PointAward(learnerId,
            completion.PointsAwarded, MissionPoints.ForCompletion(mission.Id.Value, learnerId.Value),
            $"Mission: {mission.Title}", completion.CompletedAtUtc), ct)
            ? completion.PointsAwarded : 0;

        if (!isReplay && _projector is not null) await _projector.TryRefreshAsync(learnerId, ct);

        return new CompleteMissionResponse(mission.ToLearnerResponse(progress, completion, now, _activities), awarded, isReplay);
    }
}
