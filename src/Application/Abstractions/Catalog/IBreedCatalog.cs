using Domain.Poultry.ValueObjects;

namespace Application.Abstractions.Catalog;

public interface IBreedCatalog
{
    IReadOnlyList<BreedDefinition> All { get; }
    BreedDefinition? Find(string code);
}
