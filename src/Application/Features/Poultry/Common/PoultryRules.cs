using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;

namespace Application.Features.Poultry.Common;

// Points and inventory operation keys for poultry, so each payment and each item change happens once.
public static class PoultryRules
{
    public const int CorrectCarePoints = 2;
    public const int PointsPerEgg = 1;
    public const int FeedPerServing = 1;
    public const string EggItem = "egg";

    // Poultry opens at this learner level (crops come first).
    public const int CoopRequiredLevel = 2;

    // Every new coop comes with feed for the first days.
    public static readonly IReadOnlyList<(string Item, int Quantity)> CoopStarterFeed =
        new[] { ("feed-starter", 10), ("feed-layer", 6) };

    public static string CoopStarterOperation(Coop coop) => $"coop:{coop.Id.Value}:starter";
    public static string RationOperation(Coop coop, DateTime dayUtc) => $"coop:{coop.Id.Value}:ration:{dayUtc:yyyy-MM-dd}";
    public static string FeedOperation(Chicken c, int careIndex) => $"chicken:{c.Id.Value}:feed:{careIndex}";
    public static string CollectOperation(Chicken c, int collectionIndex) => $"chicken:{c.Id.Value}:collect:{collectionIndex}";
    public static string Refund(string operation) => $"{operation}:refund";

    public static PointAward ForChickenCare(Chicken c, DateTime nowUtc) => new(c.OwnerId, CorrectCarePoints,
        $"chicken:{c.Id.Value}:care:{c.CareLog.Count - 1}", $"Poultry care: {c.CareLog[^1].Verdict}", nowUtc);

    public static PointAward ForCoopCare(Coop coop, DateTime nowUtc) => new(coop.OwnerId, CorrectCarePoints,
        $"coop:{coop.Id.Value}:care:{coop.CareLog.Count - 1}", $"Poultry care: {coop.CareLog[^1].Verdict}", nowUtc);

    // Keyed by the collection number, so a retry of the same collection never pays twice.
    public static PointAward ForEggs(Chicken c, int eggs, int collectionIndex, DateTime nowUtc) => new(c.OwnerId,
        eggs * PointsPerEgg, $"chicken:{c.Id.Value}:collect:{collectionIndex}", $"Collected {eggs} egg(s)", nowUtc);
}
