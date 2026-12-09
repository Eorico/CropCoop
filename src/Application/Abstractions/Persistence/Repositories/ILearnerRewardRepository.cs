using Domain.Gamification.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ILearnerRewardRepository
{
    Task<IReadOnlyList<LearnerReward>> ListAsync(LearnerId learnerId, CancellationToken ct);
    Task<LearnerReward?> GetAsync(LearnerId learnerId, string rewardCode, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already claimed this reward.
    Task AddAsync(LearnerReward reward, CancellationToken ct);

    Task MarkItemsDeliveredAsync(LearnerId learnerId, string rewardCode, CancellationToken ct);
}
