using Domain.Common;

namespace Application.Features.Inventory.Common;

public static class InventoryErrors
{
    public static Error UnknownItem(string code) =>
        Error.NotFound("Inventory.UnknownItem", $"There is no item called '{code}' in the catalog.");

    public static Error InsufficientItems(string name, int needed, int available) =>
        new("Inventory.InsufficientItems", $"You need {needed} {name}; you have {available}.");
}
