using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Learning.Common;
using Application.Features.Learning.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;
using MediatR;

namespace Application.Features.Learning.Queries.GetAttempt;

public sealed record GetAttemptQuery(Guid AttemptId) : IRequest<Result<AttemptResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetAttemptQueryHandler : IRequestHandler<GetAttemptQuery, Result<AttemptResponse>>
{
    private readonly IAttemptSessionRepository _attempts;
    private readonly IActivityCatalog _catalog;
    private readonly ICurrentUser _currentUser;

    public GetAttemptQueryHandler(IAttemptSessionRepository attempts, IActivityCatalog catalog, ICurrentUser currentUser)
    {
        _attempts = attempts;
        _catalog = catalog;
        _currentUser = currentUser;
    }

    public async Task<Result<AttemptResponse>> Handle(GetAttemptQuery query, CancellationToken ct)
    {
        var attempt = await _attempts.GetByIdAsync(new AttemptId(query.AttemptId), ct);
        if (attempt is null || !attempt.IsOwnedBy(_currentUser.UserId!.Value)) return LearningErrors.AttemptNotFound;

        var activity = _catalog.Find(attempt.ActivityCode);
        if (activity is null) return LearningErrors.ActivityNotFound(attempt.ActivityCode);

        return attempt.ToResponse(activity);
    }
}
