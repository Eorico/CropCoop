using Application.Abstractions.Catalog;
using Domain.Poultry.ValueObjects;

namespace Infrastructure.Catalog;

// Starter breeds. Times are simulation hours, on the same scale as the crops (days, not months).
public sealed class StaticBreedCatalog : IBreedCatalog
{
    private static TimeSpan H(double hours) => TimeSpan.FromHours(hours);

    private static readonly BreedDefinition[] Breeds =
    {
        //   code      name               lays after  egg every  feed   water  nest
        new("native", "Native chicken",   H(72),      H(24),     H(12), H(8),  3, requiredLevel: 2),
        new("layer",  "Layer hen",        H(48),      H(16),     H(12), H(8),  4, requiredLevel: 3),
    };

    private static readonly Dictionary<string, BreedDefinition> ByCode =
        Breeds.ToDictionary(b => b.Code, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<BreedDefinition> All => Breeds;
    public BreedDefinition? Find(string code) => ByCode.GetValueOrDefault(code.Trim());
}
