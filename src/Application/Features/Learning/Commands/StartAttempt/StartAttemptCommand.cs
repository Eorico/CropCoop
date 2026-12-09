using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Learning.Common;
using Application.Features.Learning.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;
using MediatR;

namespace Application.Features.Learning.Commands.StartAttempt;

// Starts an attempt at an activity, or returns the learner's unfinished one (safe to retry).
// Challenge mode is timed by the server from this moment to the last answer.
public sealed record StartAttemptCommand(string ActivityCode, bool Challenge = false) : IRequest<Result<AttemptResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class StartAttemptCommandHandler : IRequestHandler<StartAttemptCommand, Result<AttemptResponse>>
{
    private readonly IAttemptSessionRepository _attempts;
    private readonly IActivityCatalog _catalog;
    private readonly ProgressionService _progression;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public StartAttemptCommandHandler(IAttemptSessionRepository attempts, IActivityCatalog catalog,
        ProgressionService progression, ICurrentUser currentUser, TimeProvider time)
    {
        _progression = progression;
        _attempts = attempts;
        _catalog = catalog;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<AttemptResponse>> Handle(StartAttemptCommand cmd, CancellationToken ct)
    {
        var activity = _catalog.Find(cmd.ActivityCode);
        if (activity is null) return LearningErrors.ActivityNotFound(cmd.ActivityCode);

        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        if (activity.RequiredLevel > 1)
        {
            var allowed = await _progression.RequireLevelAsync(learnerId, activity.RequiredLevel, activity.Title, ct);
            if (allowed.IsFailure) return allowed.Error;
        }

        var mode = cmd.Challenge ? AttemptMode.Challenge : AttemptMode.Practice;
        var open = await _attempts.FindOpenAsync(learnerId, activity.Code, ct);
        if (open is not null)
            return open.Mode == mode ? open.ToResponse(activity) : LearningErrors.AttemptInProgress(open.Mode.ToString());

        var attempt = AttemptSession.Start(learnerId, activity, _time.GetUtcNow().UtcDateTime, mode);
        try
        {
            await _attempts.AddAsync(attempt, ct);
        }
        catch (UniqueConstraintViolationException)
        {
            // A parallel request started one first: hand back that one.
            attempt = (await _attempts.FindOpenAsync(learnerId, activity.Code, ct))!;
            if (attempt.Mode != mode) return LearningErrors.AttemptInProgress(attempt.Mode.ToString());
        }
        return attempt.ToResponse(activity);
    }
}
