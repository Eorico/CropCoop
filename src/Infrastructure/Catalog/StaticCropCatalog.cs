using Application.Abstractions.Catalog;
using Domain.Crops.ValueObjects;

namespace Infrastructure.Catalog;

// The starter crop catalog, kept in code for now. It can later be loaded from MongoDB
// (authored by an Admin) behind the same ICropCatalog port without touching any handler.
public sealed class StaticCropCatalog : ICropCatalog
{
    private static TimeSpan H(double hours) => TimeSpan.FromHours(hours);

    private static readonly CropDefinition[] Definitions =
    {
        //                code       name              seedling vegetative mature  water  fertilize yield unit
        new("pechay",  "Pechay",           H(6),  H(24), H(72),  H(12), H(24), 6,  "heads"),
        new("mustasa", "Mustasa",          H(6),  H(24), H(60),  H(10), H(24), 6,  "bundles"),
        new("lettuce", "Lettuce",          H(8),  H(30), H(96),  H(12), H(24), 5,  "heads"),
        new("tomato",  "Tomato",           H(24), H(96), H(240), H(24), H(48), 12, "fruits", requiredLevel: 2),
    };

    private static readonly Dictionary<string, CropDefinition> ByCode =
        Definitions.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<CropDefinition> All => Definitions;

    public CropDefinition? Find(string code) => ByCode.GetValueOrDefault(code.Trim());
}
