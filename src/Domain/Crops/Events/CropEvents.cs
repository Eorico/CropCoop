using Domain.Common;
using Domain.Crops.ValueObjects;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Crops.Events;

public sealed record CropPlanted(CropId CropId, LearnerId OwnerId, PlotId PlotId, string CropCode) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record CropCared(CropId CropId, LearnerId OwnerId, CareOutcome Outcome) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record CropHarvested(CropId CropId, LearnerId OwnerId, HarvestYield Yield) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
