using Application.Abstractions.Catalog;
using Domain.Learning.ValueObjects;

namespace Infrastructure.Catalog;

// Starter learning activities for crop care (plan section 9, competency map A, C, D, F).
// Content lives here for now; it can move to MongoDB (Admin-authored) behind IActivityCatalog.
public sealed class StaticActivityCatalog : IActivityCatalog
{
    private static DecisionOption O(string id, string text) => new(id, text);

    private static readonly Activity[] Activities =
    {
        new("crop-soil-prep", 1, "Soil Preparation", "Crop care A: Soil preparation",
            "Prepare cocopeat and garden soil before planting.",
            new[]
            {
                new DecisionPoint("cocopeat-steps", "Put the steps for preparing cocopeat in order.",
                    DecisionKind.OrderedSteps,
                    new[] { O("soak", "Soak the cocopeat in clean water"), O("sieve", "Sieve out lumps and long fibers"),
                            O("flush", "Flush it until the water runs clear"), O("squeeze", "Squeeze out the extra water") },
                    new[] { "sieve", "soak", "flush", "squeeze" }, 5,
                    "Right order. Sieving first gives a fine mix, and flushing washes out salts that can burn young roots.",
                    "Not quite. Sieve first, soak, flush until the water runs clear, then squeeze. Flushing removes salts that harm seedlings."),
                new DecisionPoint("unflushed-cocopeat", "Your cocopeat has not been flushed yet. What do you do first?",
                    DecisionKind.SingleChoice,
                    new[] { O("plant", "Sow the seeds right away"), O("flush", "Flush it with clean water"),
                            O("fertilize", "Mix in fertilizer"), O("sun", "Dry it in the sun") },
                    new[] { "flush" }, 5,
                    "Yes. Unflushed cocopeat holds salts and tannins that can stop seeds from growing well.",
                    "Flush it first. Unflushed cocopeat holds salts and tannins that can harm seeds and roots."),
                new DecisionPoint("loosen-tools", "Which tools help you loosen garden soil? Pick all that apply.",
                    DecisionKind.MultipleChoice,
                    new[] { O("fork", "Garden fork"), O("cultivator", "Hand cultivator"),
                            O("can", "Watering can"), O("shears", "Pruning shears") },
                    new[] { "fork", "cultivator" }, 5,
                    "Correct. A fork and a hand cultivator break up and aerate the soil.",
                    "A garden fork and a hand cultivator loosen soil. A watering can and pruning shears do other jobs."),
            }, completionBonus: 10),

        new("crop-watering", 1, "Watering Management", "Crop care C: Watering",
            "Spot under- and over-watering and water the right way.",
            new[]
            {
                new DecisionPoint("wilting-dry", "Your pechay is wilting and the topsoil is dry and cracked. What is the best action?",
                    DecisionKind.SingleChoice,
                    new[] { O("deep", "Water slowly and deeply at the base"), O("fertilize", "Add fertilizer"),
                            O("wait", "Wait for rain"), O("leaves", "Spray the leaves at noon") },
                    new[] { "deep" }, 5,
                    "Right. Dry, cracked soil and wilting mean the roots need water; watering at the base reaches them.",
                    "The plant is thirsty: water slowly and deeply at the base. Fertilizer on dry soil can burn roots.",
                    timeLimit: TimeSpan.FromSeconds(60)),
                new DecisionPoint("overwatering-signs", "Which are signs of overwatering? Pick all that apply.",
                    DecisionKind.MultipleChoice,
                    new[] { O("yellow", "Lower leaves turning yellow"), O("soggy", "Soil that stays soggy"),
                            O("crispy", "Crispy brown leaf edges with dry soil"), O("mushy", "A soft, mushy stem base") },
                    new[] { "yellow", "soggy", "mushy" }, 5,
                    "Correct. Yellow lower leaves, soggy soil and a mushy stem are classic overwatering signs.",
                    "Overwatering shows as yellow lower leaves, soggy soil and a mushy stem. Crispy edges with dry soil mean too little water."),
                new DecisionPoint("best-time", "When is the best time of day to water?",
                    DecisionKind.SingleChoice,
                    new[] { O("morning", "Early morning"), O("noon", "Noon"), O("night", "Late at night"), O("any", "Any time") },
                    new[] { "morning" }, 5,
                    "Yes. Morning water soaks in before the heat, and leaves dry during the day.",
                    "Early morning is best: less water is lost to heat, and wet leaves at night invite disease."),
            }, completionBonus: 10),

        new("crop-weeds", 1, "Weed Management", "Crop care D: Weed management",
            "Identify weeds and understand why they are removed.",
            new[]
            {
                new DecisionPoint("spot-weeds", "Which of these are weeds in a pechay bed? Pick all of them.",
                    DecisionKind.Identification,
                    new[] { O("grass", "Grass sprouting between rows"), O("pechay", "A pechay seedling"),
                            O("sedge", "Nutsedge"), O("pigweed", "Pigweed (kulitis)"), O("lettuce", "A lettuce transplant") },
                    new[] { "grass", "sedge", "pigweed" }, 6,
                    "All found. Grass, nutsedge and pigweed compete with your crop.",
                    "Grass between rows, nutsedge and pigweed are the weeds; pechay and lettuce are crops."),
                new DecisionPoint("why-weed", "Why should weeds be removed early?",
                    DecisionKind.SingleChoice,
                    new[] { O("compete", "They compete with crops for water, nutrients and light"),
                            O("wet", "They make the soil too wet"), O("good", "They only attract helpful insects"),
                            O("none", "They do not affect crops") },
                    new[] { "compete" }, 4,
                    "Right. Weeds take water, nutrients and light, and can hide pests.",
                    "Weeds compete with crops for water, nutrients and light, so remove them while they are small."),
            }, completionBonus: 10),

        new("crop-harvest", 1, "Monitoring and Harvest", "Crop care F: Monitoring and harvest",
            "Judge readiness and harvest correctly.",
            new[]
            {
                new DecisionPoint("ready", "Pechay sown 35 days ago has full, dark-green leaves about 20 cm tall. What do you do?",
                    DecisionKind.SingleChoice,
                    new[] { O("harvest", "Harvest it now"), O("wait", "Wait three more weeks"), O("feed", "Fertilize it first") },
                    new[] { "harvest" }, 5,
                    "Yes. Pechay is ready at about 30 to 40 days; waiting longer makes it tough and bolting.",
                    "It is ready: pechay is harvested at about 30 to 40 days, before it gets tough or flowers."),
                new DecisionPoint("harvest-steps", "Put the harvest steps in order.",
                    DecisionKind.OrderedSteps,
                    new[] { O("morning", "Harvest in the cool early morning"), O("cut", "Cut at the base with a clean knife"),
                            O("trim", "Remove damaged or yellow leaves"), O("shade", "Keep the harvest in a cool, shaded place") },
                    new[] { "morning", "cut", "trim", "shade" }, 5,
                    "Correct. This keeps the harvest fresh and clean.",
                    "Harvest in the cool morning, cut cleanly at the base, trim damaged leaves, then keep it cool and shaded."),
            }, completionBonus: 10),
    };

    private static readonly Dictionary<string, Activity> ByCode =
        Activities.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Activity> All => Activities;

    public Activity? Find(string code) => ByCode.GetValueOrDefault(code.Trim());
}
