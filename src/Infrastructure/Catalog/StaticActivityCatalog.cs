using Application.Abstractions.Catalog;
using Domain.Learning.ValueObjects;

namespace Infrastructure.Catalog;

// Starter learning activities for crop care and poultry management (plan section 9 competency maps).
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
            }, completionBonus: 10, requiredLevel: 2),

        // ---- Poultry management (plan section 9, competency map A-F) ----

        new("poultry-housing", 1, "Housing and Ventilation", "Poultry A: Housing",
            "Keep the chicken house dry, airy and safe.",
            new[]
            {
                new DecisionPoint("stuffy-coop", "It is a hot afternoon and the coop smells of ammonia. The birds are panting. What do you do first?",
                    DecisionKind.SingleChoice,
                    new[] { O("vent", "Open the vents and side curtains for airflow"), O("close", "Close the coop to keep out the heat"),
                            O("feed", "Give extra feed"), O("lights", "Turn on more lights") },
                    new[] { "vent" }, 5,
                    "Right. Airflow carries away heat and ammonia; panting birds are overheating.",
                    "Open the vents first. Ammonia and heat build up in a closed coop and make birds sick."),
                new DecisionPoint("good-house", "Which make a good chicken house? Pick all that apply.",
                    DecisionKind.MultipleChoice,
                    new[] { O("dry", "Dry litter on the floor"), O("space", "Enough floor space per bird"),
                            O("drafts", "Strong cold drafts at night"), O("perch", "Perches and nest boxes") },
                    new[] { "dry", "space", "perch" }, 5,
                    "Correct. Dry litter, enough space, perches and nests keep birds healthy and laying.",
                    "A good house has dry litter, enough space, perches and nest boxes. Cold drafts at night cause illness."),
            }, completionBonus: 10),

        new("poultry-feeding", 1, "Feeding", "Poultry B: Feeding",
            "Give the right feed at the right age, on schedule.",
            new[]
            {
                new DecisionPoint("chick-feed", "Your chicks are two weeks old and the feeder is empty. Which feed do you give?",
                    DecisionKind.SingleChoice,
                    new[] { O("starter", "Chick starter feed"), O("layer", "Layer feed"),
                            O("scraps", "Kitchen scraps only"), O("rice", "Uncooked rice") },
                    new[] { "starter" }, 5,
                    "Yes. Starter feed has the extra protein chicks need to grow.",
                    "Chicks need starter feed. Layer feed has calcium for eggshells that young birds do not need."),
                new DecisionPoint("layer-calcium", "Why do laying hens get layer feed?",
                    DecisionKind.SingleChoice,
                    new[] { O("calcium", "It has extra calcium for strong eggshells"), O("fat", "It makes them fat"),
                            O("cheap", "It is the cheapest feed"), O("taste", "Hens like the taste better") },
                    new[] { "calcium" }, 5,
                    "Correct. Each eggshell uses a lot of calcium.",
                    "Layer feed has extra calcium; without it, hens lay thin-shelled eggs."),
            }, completionBonus: 10),

        new("poultry-water", 1, "Clean Water", "Poultry C: Water",
            "Keep drinkers clean and full.",
            new[]
            {
                new DecisionPoint("dirty-drinker", "The drinker has green slime and dirty water. Put the steps in order.",
                    DecisionKind.OrderedSteps,
                    new[] { O("empty", "Empty the old water"), O("scrub", "Scrub the drinker"),
                            O("rinse", "Rinse it with clean water"), O("refill", "Refill with fresh, clean water") },
                    new[] { "empty", "scrub", "rinse", "refill" }, 5,
                    "Right order. A scrubbed, rinsed drinker stops germs growing in the water.",
                    "Empty it, scrub off the slime, rinse, then refill. Dirty drinkers spread disease."),
                new DecisionPoint("hot-day-water", "On a hot day, what happens to how much your birds drink?",
                    DecisionKind.SingleChoice,
                    new[] { O("more", "They drink much more; check the water more often"), O("less", "They drink less"),
                            O("same", "No change"), O("none", "They stop drinking") },
                    new[] { "more" }, 5,
                    "Yes. Birds cool themselves by drinking; on hot days check and refill more often.",
                    "Birds drink much more in the heat. Running out of water quickly stops laying."),
            }, completionBonus: 10),

        new("poultry-biosecurity", 1, "Sanitation and Biosecurity", "Poultry D: Sanitation and biosecurity",
            "Stop disease from getting in and spreading.",
            new[]
            {
                new DecisionPoint("prevent-spread", "Which steps help prevent disease spreading? Pick all that apply.",
                    DecisionKind.MultipleChoice,
                    new[] { O("footbath", "Use a footbath with disinfectant at the coop door"), O("quarantine", "Keep new birds apart for two weeks"),
                            O("visitors", "Let visitors walk in freely"), O("clean", "Remove droppings and wet litter regularly") },
                    new[] { "footbath", "quarantine", "clean" }, 6,
                    "Correct. Footbaths, quarantine and regular cleaning stop germs coming in and building up.",
                    "Footbaths, quarantining new birds and regular cleaning prevent disease. Free visitor access brings germs in."),
                new DecisionPoint("cleaning-steps", "Put the steps for cleaning the coop in order.",
                    DecisionKind.OrderedSteps,
                    new[] { O("remove", "Remove old litter and droppings"), O("wash", "Wash floors and walls"),
                            O("disinfect", "Apply disinfectant"), O("dry", "Let it dry, then add fresh litter") },
                    new[] { "remove", "wash", "disinfect", "dry" }, 5,
                    "Right. Disinfectant only works on a surface that is already clean.",
                    "Remove litter, wash, disinfect, then dry and re-litter. Disinfectant does not work through dirt."),
            }, completionBonus: 10),

        new("poultry-health", 1, "Health Monitoring", "Poultry E: Health monitoring",
            "Spot sick birds early and respond.",
            new[]
            {
                new DecisionPoint("lethargic-bird", "One hen is sitting fluffed up, eyes half closed, and not eating. What do you do first?",
                    DecisionKind.SingleChoice,
                    new[] { O("isolate", "Separate her from the flock and watch her closely"), O("ignore", "Wait a week and see"),
                            O("more-feed", "Give the whole flock more feed"), O("bath", "Give her a cold bath") },
                    new[] { "isolate" }, 5,
                    "Right. Isolating a sick bird protects the flock while you watch or get help.",
                    "Separate her first. A sick bird can infect the whole flock; then watch her or call an animal health worker."),
                new DecisionPoint("illness-signs", "Which are signs of illness? Pick all of them.",
                    DecisionKind.Identification,
                    new[] { O("droop", "Drooping wings"), O("diarrhea", "Watery or bloody droppings"),
                            O("bright", "Bright eyes and active scratching"), O("sneeze", "Sneezing or wheezing"), O("eat", "Eating eagerly") },
                    new[] { "droop", "diarrhea", "sneeze" }, 6,
                    "All found. Drooping wings, bad droppings and breathing noises mean a bird needs attention.",
                    "Drooping wings, watery or bloody droppings and sneezing are illness signs. Bright eyes and eager eating are healthy."),
            }, completionBonus: 10),

        new("poultry-production", 1, "Egg Production", "Poultry F: Production",
            "Collect, check and handle eggs.",
            new[]
            {
                new DecisionPoint("collect-often", "How often should you collect eggs?",
                    DecisionKind.SingleChoice,
                    new[] { O("daily", "At least once a day"), O("weekly", "Once a week"),
                            O("full", "Only when the nest is full"), O("never", "Leave them for the hen") },
                    new[] { "daily" }, 5,
                    "Yes. Daily collection keeps eggs clean, fresh and unbroken.",
                    "Collect at least daily. Eggs left in the nest get dirty, cracked or broody hens sit on them."),
                new DecisionPoint("reject-eggs", "Which eggs should you set aside instead of selling or storing? Pick all of them.",
                    DecisionKind.Identification,
                    new[] { O("cracked", "Cracked eggs"), O("dirty", "Eggs covered in droppings"), O("clean", "Clean, whole eggs"),
                            O("thin", "Very thin or soft shells") },
                    new[] { "cracked", "dirty", "thin" }, 6,
                    "Correct. Cracked, dirty and thin-shelled eggs can let germs in.",
                    "Cracked, dirty and thin-shelled eggs should be set aside; clean whole eggs are good."),
            }, completionBonus: 10),
    };

    private static readonly Dictionary<string, Activity> ByCode =
        Activities.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Activity> All => Activities;

    public Activity? Find(string code) => ByCode.GetValueOrDefault(code.Trim());
}
