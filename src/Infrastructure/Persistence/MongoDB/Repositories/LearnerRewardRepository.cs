using Application.Abstractions.Persistence.Repositories;
using Domain.Gamification.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class LearnerRewardRepository : ILearnerRewardRepository
{
    private readonly IMongoCollection<LearnerRewardDocument> _collection;

    public LearnerRewardRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<LearnerRewardDocument>(Collections.LearnerRewards);

    public async Task<IReadOnlyList<LearnerReward>> ListAsync(LearnerId learnerId, CancellationToken ct) =>
        (await _collection.Find(d => d.LearnerId == learnerId.Value).ToListAsync(ct)).Select(ToDomain).ToList();

    public async Task<LearnerReward?> GetAsync(LearnerId learnerId, string rewardCode, CancellationToken ct)
    {
        var key = LearnerRewardDocument.KeyFor(learnerId.Value, rewardCode);
        var doc = await _collection.Find(d => d.Id == key).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public Task AddAsync(LearnerReward reward, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(() => _collection.InsertOneAsync(new LearnerRewardDocument
        {
            Id = LearnerRewardDocument.KeyFor(reward.LearnerId.Value, reward.RewardCode),
            LearnerId = reward.LearnerId.Value,
            RewardCode = reward.RewardCode,
            ClaimedAtUtc = reward.ClaimedAtUtc,
            ItemsDelivered = reward.ItemsDelivered
        }, cancellationToken: ct), "This reward claim");

    public Task MarkItemsDeliveredAsync(LearnerId learnerId, string rewardCode, CancellationToken ct)
    {
        var key = LearnerRewardDocument.KeyFor(learnerId.Value, rewardCode);
        return _collection.UpdateOneAsync(d => d.Id == key,
            Builders<LearnerRewardDocument>.Update.Set(d => d.ItemsDelivered, true), cancellationToken: ct);
    }

    private static LearnerReward ToDomain(LearnerRewardDocument d) =>
        LearnerReward.FromPersistence(new LearnerId(d.LearnerId), d.RewardCode, d.ClaimedAtUtc, d.ItemsDelivered);
}
