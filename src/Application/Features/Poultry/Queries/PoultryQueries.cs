using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Services;
using Application.Behaviors.Authorization;
using Application.Behaviors.Caching;
using Application.Features.Poultry.Common;
using Application.Features.Poultry.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Poultry.Queries;

// The breed catalog. Any signed-in user; cached.
public sealed record GetBreedsQuery : IRequest<IReadOnlyList<BreedResponse>>, ICacheableQuery
{
    public string CacheKey => "catalog:breeds";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

public sealed class GetBreedsQueryHandler : IRequestHandler<GetBreedsQuery, IReadOnlyList<BreedResponse>>
{
    private readonly IBreedCatalog _breeds;
    public GetBreedsQueryHandler(IBreedCatalog breeds) => _breeds = breeds;

    public Task<IReadOnlyList<BreedResponse>> Handle(GetBreedsQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BreedResponse>>(_breeds.All.Select(b => b.ToResponse()).ToList());
}

// The caller's coop and every bird's current condition. Not cached (time-dependent).
public sealed record GetMyCoopQuery : IRequest<Result<CoopResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetMyCoopQueryHandler : IRequestHandler<GetMyCoopQuery, Result<CoopResponse>>
{
    private readonly ICoopRepository _coops;
    private readonly CoopView _view;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetMyCoopQueryHandler(ICoopRepository coops, CoopView view, ICurrentUser currentUser, TimeProvider time)
    {
        _coops = coops;
        _view = view;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<CoopResponse>> Handle(GetMyCoopQuery query, CancellationToken ct)
    {
        var coop = await _coops.GetByOwnerAsync(new LearnerId(_currentUser.UserId!.Value), ct);
        if (coop is null) return PoultryErrors.CoopNotFound;
        return await _view.BuildAsync(coop, _time.GetUtcNow().UtcDateTime, ct);
    }
}

// Inspect one bird: stage, hunger, thirst, eggs ready, next egg.
public sealed record GetChickenQuery(Guid ChickenId) : IRequest<Result<ChickenResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetChickenQueryHandler : IRequestHandler<GetChickenQuery, Result<ChickenResponse>>
{
    private readonly ChickenAccess _access;
    private readonly IWeatherService _weather;
    private readonly TimeProvider _time;

    public GetChickenQueryHandler(ChickenAccess access, IWeatherService weather, TimeProvider time)
    {
        _access = access;
        _weather = weather;
        _time = time;
    }

    public async Task<Result<ChickenResponse>> Handle(GetChickenQuery query, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(query.ChickenId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var now = _time.GetUtcNow().UtcDateTime;
        return loaded.Value.Chicken.ToResponse(loaded.Value.Breed, now, _weather.ReadingAt(now));
    }
}
