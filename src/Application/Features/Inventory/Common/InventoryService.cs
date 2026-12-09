using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Inventory.Entities;
using Domain.Inventory.Exceptions;
using Domain.Inventory.ValueObjects;

namespace Application.Features.Inventory.Common;

// The one way activities change a learner's items. Each operation has a key: it is applied once
// (a retry with the same key is a replay that changes nothing), fully or not at all.
// A parallel change by the same learner is retried on a fresh copy, since item changes don't conflict.
public sealed class InventoryService
{
    private const int Attempts = 8;

    private readonly IInventoryRepository _inventories;
    private readonly IItemCatalog _catalog;
    private readonly TimeProvider _time;

    public InventoryService(IInventoryRepository inventories, IItemCatalog catalog, TimeProvider time)
    {
        _inventories = inventories;
        _catalog = catalog;
        _time = time;
    }

    // Every learner's inventory is created on first use, with the catalog's starter kit.
    public async Task<LearnerInventory> GetOrCreateAsync(LearnerId learnerId, CancellationToken ct)
    {
        var existing = await _inventories.GetAsync(learnerId, ct);
        if (existing is not null) return existing;

        var created = LearnerInventory.Create(learnerId, _catalog.All, _time.GetUtcNow().UtcDateTime);
        try
        {
            await _inventories.AddAsync(created, ct);
            return (await _inventories.GetAsync(learnerId, ct))!;
        }
        catch (UniqueConstraintViolationException)
        {
            return (await _inventories.GetAsync(learnerId, ct))!;   // a parallel request created it
        }
    }

    // Fails with InsufficientItems before changing anything if a use can't be covered.
    public Result<Unit> CheckHas(LearnerInventory inventory, string itemCode, int amount)
    {
        var item = _catalog.Find(itemCode);
        if (item is null) return InventoryErrors.UnknownItem(itemCode);
        var have = inventory.QuantityOf(itemCode);
        return have >= amount ? Unit.Value : InventoryErrors.InsufficientItems(item.Name, amount, have);
    }

    public async Task<Result<InventoryOutcome>> ApplyAsync(LearnerId learnerId, string operationKey,
        IReadOnlyList<(string ItemCode, int Amount)> changes, CancellationToken ct)
    {
        var deltas = new List<ItemDelta>(changes.Count);
        foreach (var (code, amount) in changes)
        {
            var item = _catalog.Find(code);
            if (item is null) return InventoryErrors.UnknownItem(code);
            deltas.Add(new ItemDelta(item, amount));
        }

        for (var attempt = 1; ; attempt++)
        {
            var inventory = await GetOrCreateAsync(learnerId, ct);
            if (inventory.HasApplied(operationKey)) return new InventoryOutcome(Array.Empty<ItemChange>(), IsReplay: true);

            IReadOnlyList<ItemChange> applied;
            try
            {
                applied = inventory.Apply(operationKey, deltas, _time.GetUtcNow().UtcDateTime);
            }
            catch (InsufficientItemsException ex)
            {
                return InventoryErrors.InsufficientItems(_catalog.Find(ex.ItemCode)?.Name ?? ex.ItemCode, ex.Needed, ex.Available);
            }

            try
            {
                await _inventories.UpdateAsync(inventory, ct);
                return new InventoryOutcome(applied, IsReplay: false);
            }
            catch (ConcurrencyConflictException) when (attempt < Attempts)
            {
                // Another change landed first: wait a moment (random, so racers spread out) and reapply.
                await Task.Delay(Random.Shared.Next(5, 20) * attempt, ct);
            }
        }
    }

    public string NameOf(string itemCode) => _catalog.Find(itemCode)?.Name ?? itemCode;
}

public sealed record InventoryOutcome(IReadOnlyList<ItemChange> Changes, bool IsReplay);

public readonly record struct Unit
{
    public static readonly Unit Value = new();
}
