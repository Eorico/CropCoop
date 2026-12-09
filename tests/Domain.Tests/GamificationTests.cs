using Domain.Common;
using Domain.Gamification.Entities;
using Domain.Gamification.Rules;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

public class GamificationTests
{
    private static readonly LevelTable Table = new(new LevelDefinition[]
    {
        new(1, "Seedling", 0), new(2, "Sprout", 25), new(3, "Farmer", 60)
    });

    [Theory]
    [InlineData(0, 1, 2, 25, 0)]
    [InlineData(24, 1, 2, 1, 96)]
    [InlineData(25, 2, 3, 35, 0)]   // exactly on the threshold is the new level
    [InlineData(59, 2, 3, 1, 97)]
    [InlineData(60, 3, null, 0, 100)]
    [InlineData(5000, 3, null, 0, 100)]
    public void Level_follows_the_thresholds(int points, int level, int? next, int toNext, int percent)
    {
        var standing = Table.StandingFor(points);

        Assert.Equal(level, standing.Level.Number);
        Assert.Equal(next, standing.Next?.Number);
        Assert.Equal(toNext, standing.PointsToNext);
        Assert.Equal(percent, standing.ProgressPercent);
    }

    [Fact]
    public void Bad_level_tables_are_rejected()
    {
        Assert.Throws<DomainException>(() => new LevelTable(Array.Empty<LevelDefinition>()));
        Assert.Throws<DomainException>(() => new LevelTable(new[] { new LevelDefinition(1, "A", 5) }));
        Assert.Throws<DomainException>(() => new LevelTable(new[] { new LevelDefinition(1, "A", 0), new LevelDefinition(3, "C", 9) }));
        Assert.Throws<DomainException>(() => new LevelTable(new[] { new LevelDefinition(1, "A", 0), new LevelDefinition(2, "B", 0) }));
        Assert.Throws<DomainException>(() => Table.StandingFor(-1));
    }

    [Fact]
    public void Rewards_unlock_by_level_and_optionally_points()
    {
        var byLevel = new RewardDefinition("scarecrow", "Scarecrow", "", RewardKind.Decoration, 2);
        var byPoints = new RewardDefinition("gold", "Gold", "", RewardKind.Decoration, 2, requiredPoints: 40);

        Assert.False(byLevel.IsUnlockedFor(Table.StandingFor(24)));
        Assert.True(byLevel.IsUnlockedFor(Table.StandingFor(25)));
        Assert.False(byPoints.IsUnlockedFor(Table.StandingFor(39)));
        Assert.True(byPoints.IsUnlockedFor(Table.StandingFor(40)));
    }

    [Fact]
    public void Reward_definitions_are_checked()
    {
        Assert.Throws<DomainException>(() => new RewardDefinition("p", "P", "", RewardKind.ResourcePack, 1));
        Assert.Throws<DomainException>(() => new RewardDefinition("d", "D", "", RewardKind.Decoration, 1,
            items: new[] { new RewardItem("x", 1) }));
        Assert.Throws<DomainException>(() => new RewardDefinition("p", "P", "", RewardKind.ResourcePack, 1,
            items: new[] { new RewardItem("x", 0) }));
        Assert.Throws<DomainException>(() => new RewardDefinition("d", "D", "", RewardKind.Decoration, 0));
    }

    [Fact]
    public void A_claim_needs_the_reward_unlocked_and_decorations_need_no_delivery()
    {
        var pack = new RewardDefinition("pack", "Pack", "", RewardKind.ResourcePack, 2, items: new[] { new RewardItem("x", 1) });
        var sign = new RewardDefinition("sign", "Sign", "", RewardKind.Decoration, 1);
        var now = DateTime.UtcNow;

        Assert.Throws<DomainException>(() => LearnerReward.Claim(LearnerId.New(), pack, Table.StandingFor(0), now));
        Assert.False(LearnerReward.Claim(LearnerId.New(), pack, Table.StandingFor(25), now).ItemsDelivered);
        Assert.True(LearnerReward.Claim(LearnerId.New(), sign, Table.StandingFor(0), now).ItemsDelivered);
    }
}
