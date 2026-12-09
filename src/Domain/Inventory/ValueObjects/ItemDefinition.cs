using Domain.Common;

namespace Domain.Inventory.ValueObjects;

public enum ItemCategory
{
    Seed = 0,
    Fertilizer = 1,
    Feed = 2,
    Produce = 3,
    Egg = 4
}

// Catalog entry for a simulation resource. No money value: items are used up and earned by activities.
// Capacity is the most a learner can hold; StarterQuantity is what every new inventory begins with.
public sealed record ItemDefinition
{
    public string Code { get; }
    public string Name { get; }
    public ItemCategory Category { get; }
    public int Capacity { get; }
    public int StarterQuantity { get; }

    public ItemDefinition(string code, string name, ItemCategory category, int capacity, int starterQuantity = 0)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Contains('.') || code.StartsWith('$'))
            throw new DomainException("An item code must be non-empty and contain no '.' or leading '$'.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("An item needs a name.");
        if (capacity <= 0) throw new DomainException("Item capacity must be positive.");
        if (starterQuantity < 0 || starterQuantity > capacity)
            throw new DomainException("Starter quantity must be between zero and the capacity.");

        Code = code;
        Name = name;
        Category = category;
        Capacity = capacity;
        StarterQuantity = starterQuantity;
    }
}

// One line of an operation: a positive amount adds, a negative amount uses up.
public sealed record ItemDelta(ItemDefinition Item, int Amount);

// What an operation did to one item. Overflow is what did not fit (capacity); it is dropped.
public sealed record ItemChange(string ItemCode, int Requested, int Applied, int Overflow, int QuantityAfter);
