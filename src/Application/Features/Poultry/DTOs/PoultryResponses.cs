using Application.Features.Inventory.DTOs;
using Application.Features.Poultry.Common;
using Domain.Crops.ValueObjects;
using Domain.Poultry.Entities;
using Domain.Poultry.ValueObjects;

namespace Application.Features.Poultry.DTOs;

public sealed record BreedResponse(string Code, string Name, double HoursToLaying, double HoursPerEgg, double FeedIntervalHours,
    double WaterIntervalHours, int NestCapacity, string ChickFeed, string LayerFeed, int RequiredLevel);

// Everything the client needs to draw a bird and decide what to do. Times are UTC.
public sealed record ChickenResponse(Guid Id, string Name, string Breed, string Stage, string FeedState, string WaterState,
    string RightFeed, int EggsReady, DateTime? NextEggAtUtc, DateTime LaysFromUtc, int EggsCollected, int Mistakes,
    DateTime AcquiredAtUtc);

public sealed record CoopResponse(Guid Id, int Capacity, int Birds, string Cleanliness, DateTime LastCleanedAtUtc,
    string Weather, IReadOnlyList<ChickenResponse> Chickens);

public sealed record PoultryCareResponse(string Action, bool IsCorrect, string Verdict, string Feedback, int PointsAwarded,
    IReadOnlyList<ItemChangeResponse> Items, ChickenResponse? Chicken);

public sealed record CollectEggsResponse(int Eggs, string Feedback, int PointsAwarded, IReadOnlyList<ItemChangeResponse> Items,
    ChickenResponse Chicken);

public sealed record CoopBuiltResponse(CoopResponse Coop, IReadOnlyList<ItemChangeResponse> Items);

public sealed record FeedRationResponse(DateTime DayUtc, bool AlreadyClaimedToday, IReadOnlyList<ItemChangeResponse> Items);

public static class PoultryMapping
{
    public static BreedResponse ToResponse(this BreedDefinition b) => new(b.Code, b.Name, b.LayingAfter.TotalHours,
        b.LayInterval.TotalHours, b.FeedInterval.TotalHours, b.WaterInterval.TotalHours, b.NestCapacity,
        b.ChickFeedItemCode, b.LayerFeedItemCode, b.RequiredLevel);

    public static ChickenResponse ToResponse(this Chicken c, BreedDefinition b, DateTime nowUtc, WeatherReading weather) => new(
        c.Id.Value, c.Name, b.Code, c.StageAt(nowUtc, b).ToString(), c.FeedStateAt(nowUtc, b).ToString(),
        c.WaterStateAt(nowUtc, b, weather).ToString(), c.FeedItemFor(nowUtc, b), c.EggsReadyAt(nowUtc, b, weather),
        c.NextEggAtUtc(nowUtc, b, weather), c.LaysFromUtc(b), c.EggsCollected, c.Mistakes, c.AcquiredAtUtc);

    public static CoopResponse ToResponse(this Coop coop, IReadOnlyList<ChickenResponse> chickens, DateTime nowUtc,
        WeatherReading weather) => new(coop.Id.Value, coop.Capacity, coop.ChickenIds.Count,
        coop.CleanlinessAt(nowUtc).ToString(), coop.LastCleanedAtUtc, weather.Today.ToString(), chickens);

    public static PoultryCareResponse ToCareResponse(this PoultryCareOutcome o, int points, IReadOnlyList<ItemChangeResponse> items,
        ChickenResponse? chicken) => new(o.Action.ToString(), o.IsCorrect, o.Verdict.ToString(),
        PoultryFeedback.Explain(o.Verdict), points, items, chicken);
}
