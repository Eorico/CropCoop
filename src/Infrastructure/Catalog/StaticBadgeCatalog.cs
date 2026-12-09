using Application.Abstractions.Catalog;
using Domain.Gamification.ValueObjects;
using Domain.Progression.ValueObjects;

namespace Infrastructure.Catalog;

// One-time achievements. Points are small so badges reward milestones without outweighing learning.
public sealed class StaticBadgeCatalog : IBadgeCatalog
{
    public IReadOnlyList<BadgeDefinition> All { get; } = new[]
    {
        new BadgeDefinition("first-lesson", "First Lesson", "Finish your first learning activity.",
            new[] { Goal.Activity(null) }, 5),
        new BadgeDefinition("full-marks", "Full Marks", "Finish an activity with every answer right.",
            new[] { new Goal(GoalKind.PerfectActivity, null, 1) }, 5),
        new BadgeDefinition("crop-scholar", "Crop Scholar", "Finish every crop activity.",
            new[] { new Goal(GoalKind.CompleteActivityGroup, "crop-", 1) }, 10),
        new BadgeDefinition("poultry-scholar", "Poultry Scholar", "Finish every poultry activity.",
            new[] { new Goal(GoalKind.CompleteActivityGroup, "poultry-", 1) }, 10),
        new BadgeDefinition("green-thumb", "Green Thumb", "Harvest 3 crops.",
            new[] { Goal.Harvest(3) }, 10),
        new BadgeDefinition("egg-collector", "Egg Collector", "Collect 10 eggs.",
            new[] { Goal.Eggs(10) }, 10),
        new BadgeDefinition("quick-thinker", "Quick Thinker", "Earn a gold medal in a timed challenge.",
            new[] { new Goal(GoalKind.EarnChallengeMedal, "Gold", 1) }, 10),
        new BadgeDefinition("mission-ready", "Mission Ready", "Complete your first mission.",
            new[] { new Goal(GoalKind.CompleteMissions, null, 1) }, 5),
        new BadgeDefinition("master-farmer", "Master Farmer", "Reach level 6.",
            new[] { Goal.Level(6) }, 20),
    };

    public BadgeDefinition? Find(string code) =>
        All.FirstOrDefault(b => string.Equals(b.Code, code, StringComparison.OrdinalIgnoreCase));
}
