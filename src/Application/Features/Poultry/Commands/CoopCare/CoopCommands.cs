using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Application.Features.Poultry.Common;
using Application.Features.Poultry.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;
using MediatR;

namespace Application.Features.Poultry.Commands.CoopCare;

// ---- Build ----

// Builds the caller's coop (one per learner, from level 2) with a starter supply of feed.
public sealed record BuildCoopCommand : IRequest<Result<CoopBuiltResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class BuildCoopCommandHandler : IRequestHandler<BuildCoopCommand, Result<CoopBuiltResponse>>
{
    private readonly ICoopRepository _coops;
    private readonly ProgressionService _progression;
    private readonly InventoryService _inventory;
    private readonly CoopView _view;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public BuildCoopCommandHandler(ICoopRepository coops, ProgressionService progression, InventoryService inventory,
        CoopView view, ICurrentUser currentUser, TimeProvider time)
    {
        _coops = coops;
        _progression = progression;
        _inventory = inventory;
        _view = view;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<CoopBuiltResponse>> Handle(BuildCoopCommand cmd, CancellationToken ct)
    {
        var ownerId = new LearnerId(_currentUser.UserId!.Value);
        if (await _coops.GetByOwnerAsync(ownerId, ct) is not null) return PoultryErrors.CoopAlreadyExists;

        var allowed = await _progression.RequireLevelAsync(ownerId, PoultryRules.CoopRequiredLevel, "The chicken coop", ct);
        if (allowed.IsFailure) return allowed.Error;

        var now = _time.GetUtcNow().UtcDateTime;
        var coop = Coop.Build(ownerId, now);
        try
        {
            await _coops.AddAsync(coop, ct);
        }
        catch (UniqueConstraintViolationException)
        {
            return PoultryErrors.CoopAlreadyExists;   // a simultaneous request built it first
        }

        // Keyed by the coop, so the starter feed arrives once.
        var feed = await _inventory.ApplyAsync(ownerId, PoultryRules.CoopStarterOperation(coop),
            PoultryRules.CoopStarterFeed.Select(f => (f.Item, f.Quantity)).ToList(), ct);
        var items = feed.IsSuccess ? feed.Value.ToResponse(_inventory) : Array.Empty<ItemChangeResponse>();

        return new CoopBuiltResponse(await _view.BuildAsync(coop, now, ct), items);
    }
}

// ---- Clean ----

// Cleaning is judged: right when the coop is dirty, wasted effort when it is already clean.
public sealed record CleanCoopCommand : IRequest<Result<PoultryCareResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class CleanCoopCommandHandler : IRequestHandler<CleanCoopCommand, Result<PoultryCareResponse>>
{
    private readonly ICoopRepository _coops;
    private readonly IPointsLedger _ledger;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public CleanCoopCommandHandler(ICoopRepository coops, IPointsLedger ledger, ICurrentUser currentUser, TimeProvider time)
    {
        _coops = coops;
        _ledger = ledger;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<PoultryCareResponse>> Handle(CleanCoopCommand cmd, CancellationToken ct)
    {
        var coop = await _coops.GetByOwnerAsync(new LearnerId(_currentUser.UserId!.Value), ct);
        if (coop is null) return PoultryErrors.CoopNotFound;

        var now = _time.GetUtcNow().UtcDateTime;
        var outcome = coop.Clean(now);
        await _coops.UpdateAsync(coop, ct);   // a parallel clean gets 409

        var points = outcome.IsCorrect && await _ledger.AwardAsync(PoultryRules.ForCoopCare(coop, now), ct)
            ? PoultryRules.CorrectCarePoints : 0;
        return outcome.ToCareResponse(points, Array.Empty<ItemChangeResponse>(), null);
    }
}

// ---- Daily feed ration ----

// Once per UTC day the coop gets a day's feed for the birds in it: starter feed for chicks,
// layer feed for hens. This keeps the flock fed without any money; feed is still a resource to
// manage (wrong or early feedings waste it).
public sealed record ClaimFeedRationCommand : IRequest<Result<FeedRationResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class ClaimFeedRationCommandHandler : IRequestHandler<ClaimFeedRationCommand, Result<FeedRationResponse>>
{
    private readonly ICoopRepository _coops;
    private readonly IChickenRepository _chickens;
    private readonly IBreedCatalog _breeds;
    private readonly InventoryService _inventory;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public ClaimFeedRationCommandHandler(ICoopRepository coops, IChickenRepository chickens, IBreedCatalog breeds,
        InventoryService inventory, ICurrentUser currentUser, TimeProvider time)
    {
        _coops = coops;
        _chickens = chickens;
        _breeds = breeds;
        _inventory = inventory;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<FeedRationResponse>> Handle(ClaimFeedRationCommand cmd, CancellationToken ct)
    {
        var ownerId = new LearnerId(_currentUser.UserId!.Value);
        var coop = await _coops.GetByOwnerAsync(ownerId, ct);
        if (coop is null) return PoultryErrors.CoopNotFound;

        var now = _time.GetUtcNow().UtcDateTime;
        var ration = (await _chickens.ListByOwnerAsync(ownerId, ct))
            .Where(c => c.CoopId == coop.Id)
            .Select(c => (Chicken: c, Breed: _breeds.Find(c.BreedCode)))
            .Where(x => x.Breed is not null)
            .GroupBy(x => x.Chicken.FeedItemFor(now, x.Breed!))
            .Select(g => (g.Key, g.Sum(x => x.Breed!.ServingsPerDay * PoultryRules.FeedPerServing)))
            .ToList();
        if (ration.Count == 0) return PoultryErrors.EmptyCoop;

        var day = now.Date;
        var given = await _inventory.ApplyAsync(ownerId, PoultryRules.RationOperation(coop, day), ration, ct);
        if (given.IsFailure) return given.Error;
        return new FeedRationResponse(day, given.Value.IsReplay, given.Value.ToResponse(_inventory));
    }
}
