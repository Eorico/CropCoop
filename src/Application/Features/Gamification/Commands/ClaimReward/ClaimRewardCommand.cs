using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Gamification.DTOs;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Domain.Common;
using Domain.Gamification.Entities;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Gamification.Commands.ClaimReward;

// Claims an unlocked reward. Points are not spent. Each reward is claimed once per learner; a
// retry returns the claim (IsReplay) and finishes delivering a resource pack's items if an earlier
// request was cut short, without ever delivering them twice.
public sealed record ClaimRewardCommand(string RewardCode) : IRequest<Result<ClaimRewardResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class ClaimRewardCommandHandler : IRequestHandler<ClaimRewardCommand, Result<ClaimRewardResponse>>
{
    private readonly IProgressionCatalog _catalog;
    private readonly ProgressionService _progression;
    private readonly ILearnerRewardRepository _claims;
    private readonly InventoryService _inventory;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public ClaimRewardCommandHandler(IProgressionCatalog catalog, ProgressionService progression,
        ILearnerRewardRepository claims, InventoryService inventory, ICurrentUser currentUser, TimeProvider time)
    {
        _catalog = catalog;
        _progression = progression;
        _claims = claims;
        _inventory = inventory;
        _currentUser = currentUser;
        _time = time;
    }

    public static string DeliveryOperation(string rewardCode) => $"reward:{rewardCode}";

    public async Task<Result<ClaimRewardResponse>> Handle(ClaimRewardCommand cmd, CancellationToken ct)
    {
        var reward = _catalog.FindReward(cmd.RewardCode);
        if (reward is null) return GamificationErrors.RewardNotFound(cmd.RewardCode);

        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var standing = await _progression.StandingAsync(learnerId, ct);

        var claim = await _claims.GetAsync(learnerId, reward.Code, ct);
        var isReplay = claim is not null;
        if (claim is null)
        {
            if (!reward.IsUnlockedFor(standing))
                return GamificationErrors.RewardLocked(reward.Name, reward.RequiredLevel, reward.RequiredPoints);

            claim = LearnerReward.Claim(learnerId, reward, standing, _time.GetUtcNow().UtcDateTime);
            try
            {
                await _claims.AddAsync(claim, ct);
            }
            catch (UniqueConstraintViolationException)
            {
                claim = (await _claims.GetAsync(learnerId, reward.Code, ct))!;   // a parallel claim won
                isReplay = true;
            }
        }

        IReadOnlyList<ItemChangeResponse> items = Array.Empty<ItemChangeResponse>();
        if (!claim.ItemsDelivered)
        {
            // Keyed by the reward: if a parallel request delivers first, this is a replay that adds nothing.
            var delivered = await _inventory.ApplyAsync(learnerId, DeliveryOperation(reward.Code),
                reward.Items.Select(i => (i.ItemCode, i.Quantity)).ToList(), ct);
            if (delivered.IsFailure) return delivered.Error;
            await _claims.MarkItemsDeliveredAsync(learnerId, reward.Code, CancellationToken.None);
            items = delivered.Value.ToResponse(_inventory);
        }

        return new ClaimRewardResponse(reward.ToResponse(standing, claim.ClaimedAtUtc), items, isReplay);
    }
}
