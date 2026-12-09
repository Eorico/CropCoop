namespace Domain.Poultry.ValueObjects;

public enum LifeStage
{
    Chick = 0,    // too young to lay; eats starter feed
    Layer = 1     // lays eggs; eats layer feed
}

public enum FeedState
{
    Fed = 0,
    Hungry = 1,      // the last feeding ran out
    Starving = 2     // hungry for a whole extra interval
}

public enum WaterState
{
    Watered = 0,
    Thirsty = 1,
    Dehydrated = 2
}

public enum CoopCleanliness
{
    Clean = 0,
    Dirty = 1,
    Filthy = 2
}

public enum PoultryCareAction
{
    Feed = 0,
    Water = 1,
    CleanCoop = 2
}

// Why a poultry care action was judged right or wrong. The Application layer explains each one.
public enum PoultryVerdict
{
    FedHungryBird = 0,
    FedStarvingBird = 1,
    FedTooSoon = 2,
    WrongFeedForStage = 3,
    WateredThirstyBird = 10,
    RescuedDehydratedBird = 11,
    WateredTooSoon = 12,
    CleanedDirtyCoop = 20,
    CleanedFilthyCoop = 21,
    CleanedCleanCoop = 22
}

public sealed record PoultryCareOutcome(PoultryCareAction Action, PoultryVerdict Verdict, bool IsCorrect);

// One egg collection, kept so goals can count eggs collected after a date.
public sealed record EggCollection(int Eggs, DateTime AtUtc);

public sealed record PoultryCareRecord(PoultryCareAction Action, PoultryVerdict Verdict, bool WasCorrect, DateTime AtUtc);
