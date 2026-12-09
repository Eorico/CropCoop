using Application.Features.Inventory.Common;
using Domain.Inventory.Entities;
using Domain.Inventory.ValueObjects;

namespace Application.Features.Inventory.DTOs;

public sealed record ItemDefinitionResponse(string Code, string Name, string Category, int Capacity, int StarterQuantity);

public sealed record ItemStackResponse(string Code, string Name, string Category, int Quantity, int Capacity);

public sealed record InventoryResponse(IReadOnlyList<ItemStackResponse> Items, DateTime UpdatedAtUtc);

// What an action did to the learner's items: Change is negative for used, positive for gained;
// Overflow is what did not fit in storage.
public sealed record ItemChangeResponse(string Code, string Name, int Change, int Overflow, int QuantityAfter);

public static class InventoryMapping
{
    public static ItemDefinitionResponse ToResponse(this ItemDefinition d) =>
        new(d.Code, d.Name, d.Category.ToString(), d.Capacity, d.StarterQuantity);

    public static InventoryResponse ToResponse(this LearnerInventory inventory, IReadOnlyList<ItemDefinition> catalog) => new(
        catalog.Where(i => inventory.QuantityOf(i.Code) > 0)
            .Select(i => new ItemStackResponse(i.Code, i.Name, i.Category.ToString(), inventory.QuantityOf(i.Code), i.Capacity))
            .ToList(),
        inventory.UpdatedAtUtc);

    public static IReadOnlyList<ItemChangeResponse> ToResponse(this InventoryOutcome outcome, InventoryService service) =>
        outcome.Changes
            .Select(c => new ItemChangeResponse(c.ItemCode, service.NameOf(c.ItemCode), c.Applied, c.Overflow, c.QuantityAfter))
            .ToList();
}
