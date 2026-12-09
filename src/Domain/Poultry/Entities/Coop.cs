using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Events;
using Domain.Poultry.ValueObjects;

namespace Domain.Poultry.Entities;

// A learner's chicken house. It holds at most Capacity birds (the coop's version check stops two
// arrivals taking the last place) and gets dirty with time: cleaning is a judged decision.
public sealed class Coop : AggregateRoot<CoopId>
{
    public const int StarterCapacity = 4;
    public static readonly TimeSpan DirtyAfter = TimeSpan.FromHours(48);
    public static readonly TimeSpan FilthyAfter = TimeSpan.FromHours(96);

    private readonly List<Guid> _chickenIds = new();
    private readonly List<PoultryCareRecord> _careLog = new();

    public LearnerId OwnerId { get; private set; }
    public int Capacity { get; private set; }
    public DateTime BuiltAtUtc { get; private set; }
    public DateTime LastCleanedAtUtc { get; private set; }
    public IReadOnlyList<Guid> ChickenIds => _chickenIds.AsReadOnly();
    public IReadOnlyList<PoultryCareRecord> CareLog => _careLog.AsReadOnly();

    public bool IsFull => _chickenIds.Count >= Capacity;

    private Coop() { }

    public static Coop Build(LearnerId ownerId, DateTime nowUtc)
    {
        if (ownerId.Value == Guid.Empty) throw new DomainException("A coop needs an owner.");
        var coop = new Coop
        {
            Id = CoopId.New(), OwnerId = ownerId, Capacity = StarterCapacity, BuiltAtUtc = nowUtc, LastCleanedAtUtc = nowUtc
        };
        coop.Raise(new CoopBuilt(coop.Id, ownerId));
        return coop;
    }

    public static Coop FromPersistence(CoopId id, LearnerId ownerId, int capacity, DateTime builtAtUtc,
        DateTime lastCleanedAtUtc, IEnumerable<Guid> chickenIds, IEnumerable<PoultryCareRecord> careLog, long version)
    {
        var coop = new Coop
        {
            Id = id, OwnerId = ownerId, Capacity = capacity, BuiltAtUtc = builtAtUtc, LastCleanedAtUtc = lastCleanedAtUtc
        };
        coop._chickenIds.AddRange(chickenIds);
        coop._careLog.AddRange(careLog);
        coop.RestoreVersion(version);
        return coop;
    }

    public bool IsOwnedBy(Guid learnerId) => OwnerId.Value == learnerId;

    public CoopCleanliness CleanlinessAt(DateTime nowUtc)
    {
        var since = nowUtc - LastCleanedAtUtc;
        return since < DirtyAfter ? CoopCleanliness.Clean : since < FilthyAfter ? CoopCleanliness.Dirty : CoopCleanliness.Filthy;
    }

    public void Admit(ChickenId chickenId)
    {
        if (IsFull) throw new DomainException($"The coop is full ({Capacity} birds).");
        if (_chickenIds.Contains(chickenId.Value)) throw new DomainException("That bird is already in the coop.");
        _chickenIds.Add(chickenId.Value);
    }

    // Undo an admission whose chicken could not be saved.
    public void Release(ChickenId chickenId) => _chickenIds.Remove(chickenId.Value);

    // Cleaning is right when the coop is dirty; cleaning a clean coop is wasted effort (recorded).
    public PoultryCareOutcome Clean(DateTime nowUtc)
    {
        var verdict = CleanlinessAt(nowUtc) switch
        {
            CoopCleanliness.Filthy => PoultryVerdict.CleanedFilthyCoop,
            CoopCleanliness.Dirty => PoultryVerdict.CleanedDirtyCoop,
            _ => PoultryVerdict.CleanedCleanCoop
        };
        var correct = verdict != PoultryVerdict.CleanedCleanCoop;
        LastCleanedAtUtc = nowUtc;

        var outcome = new PoultryCareOutcome(PoultryCareAction.CleanCoop, verdict, correct);
        _careLog.Add(new PoultryCareRecord(PoultryCareAction.CleanCoop, verdict, correct, nowUtc));
        Raise(new PoultryCared(OwnerId, Id.Value, outcome));
        return outcome;
    }
}
