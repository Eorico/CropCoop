using Domain.Poultry.ValueObjects;

namespace Application.Features.Poultry.Common;

// The explanation shown after each poultry care decision, in one table.
public static class PoultryFeedback
{
    private static readonly IReadOnlyDictionary<PoultryVerdict, string> Text = new Dictionary<PoultryVerdict, string>
    {
        [PoultryVerdict.FedHungryBird] = "Good. She was hungry and got the right feed for her age.",
        [PoultryVerdict.FedStarvingBird] = "Right feed, but late: she had gone hungry a long time. Hungry hens stop laying, so feed on schedule.",
        [PoultryVerdict.FedTooSoon] = "Not yet. She had already eaten. Extra feed is wasted and spoils in the feeder.",
        [PoultryVerdict.WrongFeedForStage] = "Wrong feed. Chicks need starter feed (more protein); laying hens need layer feed (more calcium for eggshells).",
        [PoultryVerdict.WateredThirstyBird] = "Good. Fresh, clean water keeps birds healthy and laying.",
        [PoultryVerdict.RescuedDehydratedBird] = "Just in time: she was dehydrated. Birds without water stop laying quickly, especially on hot days.",
        [PoultryVerdict.WateredTooSoon] = "The drinker was still full. Check the water before refilling.",
        [PoultryVerdict.CleanedDirtyCoop] = "Good. Removing droppings and old litter keeps disease and smell down.",
        [PoultryVerdict.CleanedFilthyCoop] = "Needed badly: a filthy coop spreads disease. Clean before it gets this bad.",
        [PoultryVerdict.CleanedCleanCoop] = "The coop was already clean. Clean on a schedule, not more often than needed.",
    };

    public static string Explain(PoultryVerdict verdict) => Text[verdict];

    public static string ForCollection(int eggs) =>
        $"You collected {eggs} egg{(eggs == 1 ? "" : "s")}. Collect daily so eggs stay clean and fresh.";
}
