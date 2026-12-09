using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Inventory.Exceptions;
using Domain.Inventory.ValueObjects;

namespace Domain.Inventory.Entities;

// A learner's simulation resources. Every change is an operation with a key: an operation applies
// fully or not at all, never twice (the key is remembered), and never drives a quantity below zero
// or above the item's capacity (extra is dropped and reported as overflow).
public sealed class LearnerInventory : AggregateRoot<LearnerId>
{
    // Enough history to recognise retries; activities guard their own once-only rules as well.
    public const int RememberedOperations = 200;
    public const string StarterKitOperation = "starter-kit";

    private readonly Dictionary<string, int> _holdings = new(StringComparer.Ordinal);
    private readonly List<string> _recentOperations = new();

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public IReadOnlyDictionary<string, int> Holdings => _holdings;
    public IReadOnlyList<string> RecentOperations => _recentOperations.AsReadOnly();

    private LearnerInventory() { }

    // A new inventory starts with each catalog item's starter quantity.
    public static LearnerInventory Create(LearnerId learnerId, IEnumerable<ItemDefinition> catalog, DateTime nowUtc)
    {
        if (learnerId.Value == Guid.Empty) throw new DomainException("An inventory needs a learner.");
        var inventory = new LearnerInventory { Id = learnerId, CreatedAtUtc = nowUtc, UpdatedAtUtc = nowUtc };
        var kit = catalog.Where(i => i.StarterQuantity > 0).Select(i => new ItemDelta(i, i.StarterQuantity)).ToList();
        if (kit.Count > 0) inventory.Apply(StarterKitOperation, kit, nowUtc);
        return inventory;
    }

    public static LearnerInventory FromPersistence(LearnerId learnerId, IReadOnlyDictionary<string, int> holdings,
        IEnumerable<string> recentOperations, DateTime createdAtUtc, DateTime updatedAtUtc, long version)
    {
        var inventory = new LearnerInventory { Id = learnerId, CreatedAtUtc = createdAtUtc, UpdatedAtUtc = updatedAtUtc };
        foreach (var (code, quantity) in holdings.Where(h => h.Value > 0)) inventory._holdings[code] = quantity;
        inventory._recentOperations.AddRange(recentOperations);
        inventory.RestoreVersion(version);
        return inventory;
    }

    public int QuantityOf(string itemCode) => _holdings.GetValueOrDefault(itemCode);

    public bool HasApplied(string operationKey) => _recentOperations.Contains(operationKey);

    // Applies every delta or none. Uses come first in the check, so an operation that needs
    // something the learner lacks changes nothing. Throws InsufficientItemsException.
    public IReadOnlyList<ItemChange> Apply(string operationKey, IReadOnlyList<ItemDelta> deltas, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(operationKey)) throw new DomainException("An inventory operation needs a key.");
        if (HasApplied(operationKey)) throw new DomainException($"Operation '{operationKey}' was already applied.");
        if (deltas.Count == 0 || deltas.Any(d => d.Amount == 0)) throw new DomainException("An operation must change something.");
        if (deltas.GroupBy(d => d.Item.Code).Any(g => g.Count() > 1))
            throw new DomainException("List each item once per operation.");

        foreach (var use in deltas.Where(d => d.Amount < 0))
        {
            var have = QuantityOf(use.Item.Code);
            if (have < -use.Amount) throw new InsufficientItemsException(use.Item.Code, -use.Amount, have);
        }

        var changes = new List<ItemChange>(deltas.Count);
        foreach (var d in deltas)
        {
            var before = QuantityOf(d.Item.Code);
            var after = d.Amount > 0 ? Math.Min(d.Item.Capacity, before + d.Amount) : before + d.Amount;
            // An item already above a lowered capacity keeps what it has; it just can't grow.
            if (d.Amount > 0 && before > d.Item.Capacity) after = before;

            if (after > 0) _holdings[d.Item.Code] = after; else _holdings.Remove(d.Item.Code);
            var applied = after - before;
            changes.Add(new ItemChange(d.Item.Code, d.Amount, applied, d.Amount > 0 ? d.Amount - applied : 0, after));
        }

        _recentOperations.Add(operationKey);
        if (_recentOperations.Count > RememberedOperations)
            _recentOperations.RemoveRange(0, _recentOperations.Count - RememberedOperations);
        UpdatedAtUtc = nowUtc;
        return changes;
    }
}
