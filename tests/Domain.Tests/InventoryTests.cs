using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Inventory.Entities;
using Domain.Inventory.Exceptions;
using Domain.Inventory.ValueObjects;

namespace Domain.Tests;

public class InventoryTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly ItemDefinition Seeds = new("seed-pechay", "Pechay seeds", ItemCategory.Seed, 10, 5);
    private static readonly ItemDefinition Produce = new("produce-pechay", "Pechay", ItemCategory.Produce, 20);
    private static readonly ItemDefinition[] Catalog = { Seeds, Produce };

    private static LearnerInventory NewInventory() => LearnerInventory.Create(LearnerId.New(), Catalog, Now);
    private static ItemDelta D(ItemDefinition item, int amount) => new(item, amount);

    [Fact]
    public void A_new_inventory_holds_the_starter_kit()
    {
        var inventory = NewInventory();

        Assert.Equal(5, inventory.QuantityOf("seed-pechay"));
        Assert.Equal(0, inventory.QuantityOf("produce-pechay"));
        Assert.True(inventory.HasApplied(LearnerInventory.StarterKitOperation));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(4, 1)]
    public void Using_down_to_zero_is_fine(int use, int left)
    {
        var inventory = NewInventory();
        inventory.Apply("use", new[] { D(Seeds, -use) }, Now);
        Assert.Equal(left, inventory.QuantityOf("seed-pechay"));
        Assert.DoesNotContain("seed-pechay", inventory.Holdings.Where(h => h.Value == 0).Select(h => h.Key));
    }

    [Fact]
    public void Quantities_never_go_below_zero_and_a_failed_operation_changes_nothing()
    {
        var inventory = NewInventory();

        var ex = Assert.Throws<InsufficientItemsException>(() =>
            inventory.Apply("plant-and-sell", new[] { D(Produce, 3), D(Seeds, -6) }, Now));

        Assert.Equal((6, 5), (ex.Needed, ex.Available));
        Assert.Equal(5, inventory.QuantityOf("seed-pechay"));
        Assert.Equal(0, inventory.QuantityOf("produce-pechay"));   // the gain in the same operation didn't happen
        Assert.False(inventory.HasApplied("plant-and-sell"));
    }

    [Fact]
    public void Gains_stop_at_capacity_and_report_the_overflow()
    {
        var inventory = NewInventory();

        var change = Assert.Single(inventory.Apply("harvest", new[] { D(Seeds, 8) }, Now));

        Assert.Equal(10, inventory.QuantityOf("seed-pechay"));
        Assert.Equal(new ItemChange("seed-pechay", 8, 5, 3, 10), change);
    }

    [Fact]
    public void An_operation_applies_once()
    {
        var inventory = NewInventory();
        inventory.Apply("crop:1:harvest", new[] { D(Produce, 4) }, Now);

        Assert.Throws<DomainException>(() => inventory.Apply("crop:1:harvest", new[] { D(Produce, 4) }, Now));
        Assert.Equal(4, inventory.QuantityOf("produce-pechay"));
    }

    [Fact]
    public void Only_recent_operations_are_remembered()
    {
        var inventory = NewInventory();
        for (var i = 0; i < LearnerInventory.RememberedOperations + 5; i++)
            inventory.Apply($"op-{i}", new[] { D(Produce, 1) }, Now);

        Assert.Equal(LearnerInventory.RememberedOperations, inventory.RecentOperations.Count);
        Assert.False(inventory.HasApplied("op-0"));
        Assert.True(inventory.HasApplied($"op-{LearnerInventory.RememberedOperations + 4}"));
    }

    [Fact]
    public void Bad_operations_and_definitions_are_rejected()
    {
        var inventory = NewInventory();
        Assert.Throws<DomainException>(() => inventory.Apply("zero", new[] { D(Seeds, 0) }, Now));
        Assert.Throws<DomainException>(() => inventory.Apply("twice", new[] { D(Seeds, 1), D(Seeds, 1) }, Now));
        Assert.Throws<DomainException>(() => new ItemDefinition("a.b", "X", ItemCategory.Seed, 5));
        Assert.Throws<DomainException>(() => new ItemDefinition("x", "X", ItemCategory.Seed, 5, 6));
    }
}
