using Application.Abstractions.Catalog;
using Domain.Inventory.ValueObjects;

namespace Infrastructure.Catalog;

// The starter item catalog: what can be held, how much, and what every learner starts with.
// Seeds and produce follow the crop catalog's codes (seed-{crop}, produce-{crop}).
public sealed class StaticItemCatalog : IItemCatalog
{
    private static readonly ItemDefinition[] Items =
    {
        //    code                 name                  category                 capacity starter
        new("seed-pechay",      "Pechay seeds",       ItemCategory.Seed,       50,  5),
        new("seed-mustasa",     "Mustasa seeds",      ItemCategory.Seed,       50,  5),
        new("seed-lettuce",     "Lettuce seeds",      ItemCategory.Seed,       50,  3),
        new("seed-tomato",      "Tomato seeds",       ItemCategory.Seed,       50),      // tomato unlocks at level 2, with its seed pack
        new("fertilizer",       "Organic fertilizer", ItemCategory.Fertilizer, 50,  10),
        new("produce-pechay",   "Pechay",             ItemCategory.Produce,    200),
        new("produce-mustasa",  "Mustasa",            ItemCategory.Produce,    200),
        new("produce-lettuce",  "Lettuce",            ItemCategory.Produce,    200),
        new("produce-tomato",   "Tomatoes",           ItemCategory.Produce,    200),
        // Poultry (Phase 7) resources, listed now so the catalog is complete.
        new("feed-starter",     "Chick starter feed", ItemCategory.Feed,       100),
        new("feed-layer",       "Layer feed",         ItemCategory.Feed,       100),
        new("egg",              "Eggs",               ItemCategory.Egg,        300),
    };

    private static readonly Dictionary<string, ItemDefinition> ByCode =
        Items.ToDictionary(i => i.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ItemDefinition> All => Items;

    public ItemDefinition? Find(string code) => ByCode.GetValueOrDefault(code.Trim());
}
