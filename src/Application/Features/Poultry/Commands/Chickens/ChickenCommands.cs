using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Services;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Application.Features.Poultry.Common;
using Application.Features.Poultry.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Inventory.ValueObjects;
using Domain.Poultry.Entities;
using MediatR;

namespace Application.Features.Poultry.Commands.Chickens;

// ---- Acquire ----

// Brings a chick of a catalog breed into the caller's coop, if there is room.
public sealed record AcquireChickenCommand(string BreedCode, string? Name) : IRequest<Result<ChickenResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class AcquireChickenCommandHandler : IRequestHandler<AcquireChickenCommand, Result<ChickenResponse>>
{
    private const int ClaimAttempts = 5;

    private readonly ICoopRepository _coops;
    private readonly IChickenRepository _chickens;
    private readonly IBreedCatalog _breeds;
    private readonly ProgressionService _progression;
    private readonly IWeatherService _weather;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public AcquireChickenCommandHandler(ICoopRepository coops, IChickenRepository chickens, IBreedCatalog breeds,
        ProgressionService progression, IWeatherService weather, ICurrentUser currentUser, TimeProvider time)
    {
        _coops = coops;
        _chickens = chickens;
        _breeds = breeds;
        _progression = progression;
        _weather = weather;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<ChickenResponse>> Handle(AcquireChickenCommand cmd, CancellationToken ct)
    {
        var breed = _breeds.Find(cmd.BreedCode);
        if (breed is null) return PoultryErrors.UnknownBreed(cmd.BreedCode);

        var ownerId = new LearnerId(_currentUser.UserId!.Value);
        if (breed.RequiredLevel > 1)
        {
            var allowed = await _progression.RequireLevelAsync(ownerId, breed.RequiredLevel, breed.Name, ct);
            if (allowed.IsFailure) return allowed.Error;
        }

        var now = _time.GetUtcNow().UtcDateTime;
        Coop? coop = null;
        Chicken? chicken = null;

        // 1. Take a place in the coop. Its version check means the last place goes to one request only.
        for (var attempt = 1; ; attempt++)
        {
            coop = await _coops.GetByOwnerAsync(ownerId, ct);
            if (coop is null) return PoultryErrors.CoopNotFound;
            if (coop.IsFull) return PoultryErrors.CoopFull(coop.Capacity);

            chicken = Chicken.Acquire(ownerId, coop.Id, breed, cmd.Name, now);
            coop.Admit(chicken.Id);
            try
            {
                await _coops.UpdateAsync(coop, ct);
                break;
            }
            catch (ConcurrencyConflictException) when (attempt < ClaimAttempts)
            {
                await Task.Delay(Random.Shared.Next(5, 20) * attempt, ct);
            }
        }

        // 2. Save the bird. If that fails, give the place back.
        try
        {
            await _chickens.AddAsync(chicken, ct);
        }
        catch
        {
            await ReleaseAsync(ownerId, chicken);
            throw;
        }

        return chicken.ToResponse(breed, now, _weather.ReadingAt(now));
    }

    private async Task ReleaseAsync(LearnerId ownerId, Chicken chicken)
    {
        for (var attempt = 1; attempt <= ClaimAttempts; attempt++)
        {
            var fresh = await _coops.GetByOwnerAsync(ownerId, CancellationToken.None);
            if (fresh is null || !fresh.ChickenIds.Contains(chicken.Id.Value)) return;
            fresh.Release(chicken.Id);
            try
            {
                await _coops.UpdateAsync(fresh, CancellationToken.None);
                return;
            }
            catch (ConcurrencyConflictException) { }
        }
    }
}

// ---- Feed ----

// The learner picks which feed to give. One serving is used up whatever the verdict.
public sealed record FeedChickenCommand(Guid ChickenId, string FeedItemCode) : IRequest<Result<PoultryCareResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class FeedChickenCommandHandler : IRequestHandler<FeedChickenCommand, Result<PoultryCareResponse>>
{
    private readonly ChickenAccess _access;
    private readonly IChickenRepository _chickens;
    private readonly IItemCatalog _items;
    private readonly InventoryService _inventory;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly TimeProvider _time;

    public FeedChickenCommandHandler(ChickenAccess access, IChickenRepository chickens, IItemCatalog items,
        InventoryService inventory, IWeatherService weather, IPointsLedger ledger, TimeProvider time)
    {
        _access = access;
        _chickens = chickens;
        _items = items;
        _inventory = inventory;
        _weather = weather;
        _ledger = ledger;
        _time = time;
    }

    public async Task<Result<PoultryCareResponse>> Handle(FeedChickenCommand cmd, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(cmd.ChickenId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var (chicken, breed) = loaded.Value;

        var feed = _items.Find(cmd.FeedItemCode);
        if (feed is null) return InventoryErrors.UnknownItem(cmd.FeedItemCode);
        if (feed.Category != ItemCategory.Feed) return PoultryErrors.NotFeed;

        // Keyed by the care entry about to be written: a retry of this action can't use two servings.
        var operation = PoultryRules.FeedOperation(chicken, chicken.CareLog.Count);
        var used = await _inventory.ApplyAsync(chicken.OwnerId, operation,
            new[] { (feed.Code, -PoultryRules.FeedPerServing) }, ct);
        if (used.IsFailure) return used.Error;

        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        var outcome = chicken.Feed(now, breed, weather, feed.Code);
        try
        {
            await _chickens.UpdateAsync(chicken, ct);   // a parallel action on the same bird gets 409
        }
        catch (ConcurrencyConflictException)
        {
            if (!used.Value.IsReplay)
                await _inventory.ApplyAsync(chicken.OwnerId, PoultryRules.Refund(operation),
                    new[] { (feed.Code, PoultryRules.FeedPerServing) }, CancellationToken.None);
            throw;
        }

        var points = outcome.IsCorrect && await _ledger.AwardAsync(PoultryRules.ForChickenCare(chicken, now), ct)
            ? PoultryRules.CorrectCarePoints : 0;
        return outcome.ToCareResponse(points, used.Value.ToResponse(_inventory), chicken.ToResponse(breed, now, weather));
    }
}

// ---- Water ----

// Water is free; the decision is when to give it.
public sealed record WaterChickenCommand(Guid ChickenId) : IRequest<Result<PoultryCareResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class WaterChickenCommandHandler : IRequestHandler<WaterChickenCommand, Result<PoultryCareResponse>>
{
    private readonly ChickenAccess _access;
    private readonly IChickenRepository _chickens;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly TimeProvider _time;

    public WaterChickenCommandHandler(ChickenAccess access, IChickenRepository chickens, IWeatherService weather,
        IPointsLedger ledger, TimeProvider time)
    {
        _access = access;
        _chickens = chickens;
        _weather = weather;
        _ledger = ledger;
        _time = time;
    }

    public async Task<Result<PoultryCareResponse>> Handle(WaterChickenCommand cmd, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(cmd.ChickenId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var (chicken, breed) = loaded.Value;

        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        var outcome = chicken.Water(now, breed, weather);
        await _chickens.UpdateAsync(chicken, ct);

        var points = outcome.IsCorrect && await _ledger.AwardAsync(PoultryRules.ForChickenCare(chicken, now), ct)
            ? PoultryRules.CorrectCarePoints : 0;
        return outcome.ToCareResponse(points, Array.Empty<ItemChangeResponse>(), chicken.ToResponse(breed, now, weather));
    }
}

// ---- Collect eggs ----

// Takes every ready egg into the inventory and pays a point per egg.
// Exactly once: the eggs are added under a key made from the collection number, before the bird
// is saved. Two parallel collections share that key, so the eggs go in once; the bird's version
// check then lets only one of them save (the other gets 409). A retry after a crash between the two
// steps reuses the same key, so it adds nothing more and simply saves the bird.
public sealed record CollectEggsCommand(Guid ChickenId) : IRequest<Result<CollectEggsResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class CollectEggsCommandHandler : IRequestHandler<CollectEggsCommand, Result<CollectEggsResponse>>
{
    private readonly ChickenAccess _access;
    private readonly IChickenRepository _chickens;
    private readonly InventoryService _inventory;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly TimeProvider _time;

    public CollectEggsCommandHandler(ChickenAccess access, IChickenRepository chickens, InventoryService inventory,
        IWeatherService weather, IPointsLedger ledger, TimeProvider time)
    {
        _access = access;
        _chickens = chickens;
        _inventory = inventory;
        _weather = weather;
        _ledger = ledger;
        _time = time;
    }

    public async Task<Result<CollectEggsResponse>> Handle(CollectEggsCommand cmd, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(cmd.ChickenId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var (chicken, breed) = loaded.Value;

        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        if (chicken.EggsReadyAt(now, breed, weather) == 0) return PoultryErrors.NoEggs(chicken.NextEggAtUtc(now, breed, weather));

        var collectionIndex = chicken.Collections;
        var eggs = chicken.CollectEggs(now, breed, weather);

        var stored = await _inventory.ApplyAsync(chicken.OwnerId, PoultryRules.CollectOperation(chicken, collectionIndex),
            new[] { (PoultryRules.EggItem, eggs) }, ct);
        if (stored.IsFailure) return stored.Error;

        await _chickens.UpdateAsync(chicken, ct);   // a parallel collection gets 409

        var points = await _ledger.AwardAsync(PoultryRules.ForEggs(chicken, eggs, collectionIndex, now), ct)
            ? eggs * PoultryRules.PointsPerEgg : 0;
        return new CollectEggsResponse(eggs, PoultryFeedback.ForCollection(eggs), points,
            stored.Value.ToResponse(_inventory), chicken.ToResponse(breed, now, weather));
    }
}
