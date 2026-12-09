using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Gamification.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Gamification.Queries.GetMyPoints;

// The caller's points (from the ledger) and level. Not cached: it gates content.
public sealed record GetMyPointsQuery : IRequest<PointsSummaryResponse>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetMyPointsQueryHandler : IRequestHandler<GetMyPointsQuery, PointsSummaryResponse>
{
    private readonly ProgressionService _progression;
    private readonly ICurrentUser _currentUser;

    public GetMyPointsQueryHandler(ProgressionService progression, ICurrentUser currentUser)
    {
        _progression = progression;
        _currentUser = currentUser;
    }

    public async Task<PointsSummaryResponse> Handle(GetMyPointsQuery query, CancellationToken ct)
    {
        var standing = await _progression.StandingAsync(new LearnerId(_currentUser.UserId!.Value), ct);
        return new PointsSummaryResponse(standing.Points, standing.ToResponse());
    }
}
