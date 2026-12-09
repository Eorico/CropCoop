using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Gamification.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Gamification.Queries.GetRewards;

// Every reward with the caller's status for it: Locked, Available or Claimed.
public sealed record GetRewardsQuery : IRequest<IReadOnlyList<RewardResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetRewardsQueryHandler : IRequestHandler<GetRewardsQuery, IReadOnlyList<RewardResponse>>
{
    private readonly IProgressionCatalog _catalog;
    private readonly ProgressionService _progression;
    private readonly ILearnerRewardRepository _claims;
    private readonly ICurrentUser _currentUser;

    public GetRewardsQueryHandler(IProgressionCatalog catalog, ProgressionService progression,
        ILearnerRewardRepository claims, ICurrentUser currentUser)
    {
        _catalog = catalog;
        _progression = progression;
        _claims = claims;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<RewardResponse>> Handle(GetRewardsQuery query, CancellationToken ct)
    {
        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var standing = await _progression.StandingAsync(learnerId, ct);
        var claimed = (await _claims.ListAsync(learnerId, ct)).ToDictionary(c => c.RewardCode, c => c.ClaimedAtUtc);

        return _catalog.Rewards
            .Select(r => r.ToResponse(standing, claimed.TryGetValue(r.Code, out var at) ? at : null))
            .ToList();
    }
}
