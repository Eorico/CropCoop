using Application.Abstractions.Catalog;
using Domain.Gamification.Rules;
using Domain.Gamification.ValueObjects;

namespace Infrastructure.Catalog;

// Level thresholds and rewards. Points are earned (never bought or spent); a learner's level is
// worked out from their ledger total, and rewards unlock by level (and sometimes by points too).
public sealed class StaticProgressionCatalog : IProgressionCatalog
{
    private static readonly LevelTable LevelTable = new(new LevelDefinition[]
    {
        new(1, "Seedling",       0),
        new(2, "Sprout",         25),
        new(3, "Young Farmer",   60),
        new(4, "Farmer",         120),
        new(5, "Skilled Farmer", 200),
        new(6, "Master Farmer",  300),
    });

    private static readonly RewardDefinition[] RewardList =
    {
        new("farm-sign",        "Wooden farm sign",   "A sign with your farm's name.",            RewardKind.Decoration, 1),
        new("greens-seed-pack", "Greens seed pack",   "More pechay and mustasa seeds.",           RewardKind.ResourcePack, 2,
            items: new[] { new RewardItem("seed-pechay", 5), new RewardItem("seed-mustasa", 5) }),
        new("scarecrow",        "Scarecrow",          "Keeps the birds off your seedlings.",      RewardKind.Decoration, 2),
        new("fertilizer-sack",  "Fertilizer sack",    "Ten more bags of organic fertilizer.",     RewardKind.ResourcePack, 3,
            items: new[] { new RewardItem("fertilizer", 10) }),
        new("flower-border",    "Flower border",      "Marigolds around your plots.",             RewardKind.Decoration, 3),
        new("tomato-seed-pack", "Tomato seed pack",   "Your first tomato seeds (tomato unlocks at level 2).", RewardKind.ResourcePack, 2,
            items: new[] { new RewardItem("seed-tomato", 5) }),
        new("starter-feed",     "Chick starter feed", "Feed for your first chicks.",              RewardKind.ResourcePack, 4,
            items: new[] { new RewardItem("feed-starter", 20) }),
        new("golden-can",       "Golden watering can", "For learners past 250 points.",           RewardKind.Decoration, 5, requiredPoints: 250),
        new("farm-trophy",      "Master farmer trophy", "The top of the ladder.",                 RewardKind.Decoration, 6),
    };

    private static readonly Dictionary<string, RewardDefinition> ByCode =
        RewardList.ToDictionary(r => r.Code, StringComparer.OrdinalIgnoreCase);

    public LevelTable Levels => LevelTable;
    public IReadOnlyList<RewardDefinition> Rewards => RewardList;
    public RewardDefinition? FindReward(string code) => ByCode.GetValueOrDefault(code.Trim());
}
