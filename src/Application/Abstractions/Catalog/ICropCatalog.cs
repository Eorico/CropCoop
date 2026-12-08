using Domain.Crops.ValueObjects;

namespace Application.Abstractions.Catalog;

// Read-only crop definitions (game content), kept apart from the crops learners plant.
public interface ICropCatalog
{
    IReadOnlyList<CropDefinition> All { get; }
    CropDefinition? Find(string code);
}
