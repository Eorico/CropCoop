using Domain.Common;

namespace Domain.Poultry.ValueObjects;

// Catalog entry for a kind of chicken. All times are simulation time on the server clock.
//  - a chick needs starter feed until it starts laying (LayingAfter), then layer feed;
//  - one feeding lasts FeedInterval, one watering WaterInterval (half as long on hot days);
//  - a laying hen lays one egg per LayInterval while she is fed and watered;
//  - the nest holds NestCapacity eggs; while it is full she lays no more.
public sealed record BreedDefinition
{
    public string Code { get; }
    public string Name { get; }
    public TimeSpan LayingAfter { get; }
    public TimeSpan LayInterval { get; }
    public TimeSpan FeedInterval { get; }
    public TimeSpan WaterInterval { get; }
    public int NestCapacity { get; }
    public string ChickFeedItemCode { get; }
    public string LayerFeedItemCode { get; }
    public int RequiredLevel { get; }

    public BreedDefinition(string code, string name, TimeSpan layingAfter, TimeSpan layInterval, TimeSpan feedInterval,
        TimeSpan waterInterval, int nestCapacity, string chickFeedItemCode = "feed-starter",
        string layerFeedItemCode = "feed-layer", int requiredLevel = 1)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("A breed needs a code.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A breed needs a name.");
        if (layingAfter < TimeSpan.Zero) throw new DomainException("Laying age cannot be negative.");
        if (layInterval <= TimeSpan.Zero || feedInterval <= TimeSpan.Zero || waterInterval <= TimeSpan.Zero)
            throw new DomainException("Breed intervals must be positive.");
        if (nestCapacity < 1) throw new DomainException("A nest must hold at least one egg.");
        if (requiredLevel < 1) throw new DomainException("A breed's level must be at least 1.");

        Code = code;
        Name = name;
        LayingAfter = layingAfter;
        LayInterval = layInterval;
        FeedInterval = feedInterval;
        WaterInterval = waterInterval;
        NestCapacity = nestCapacity;
        ChickFeedItemCode = chickFeedItemCode;
        LayerFeedItemCode = layerFeedItemCode;
        RequiredLevel = requiredLevel;
    }

    // Feed servings one bird eats in a day, rounded up.
    public int ServingsPerDay => (int)Math.Ceiling(TimeSpan.FromDays(1) / FeedInterval);
}
