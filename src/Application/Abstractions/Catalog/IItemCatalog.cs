using Domain.Inventory.ValueObjects;

namespace Application.Abstractions.Catalog;

// Simulation resources that may exist in an inventory. Anything not here can't be added.
public interface IItemCatalog
{
    IReadOnlyList<ItemDefinition> All { get; }
    ItemDefinition? Find(string code);
}
