using Application.Abstractions.Catalog;
using Application.Behaviors.Caching;
using Application.Features.Gamification.DTOs;
using MediatR;

namespace Application.Features.Gamification.Queries.GetLevels;

// The level thresholds. Any signed-in user; cached.
public sealed record GetLevelsQuery : IRequest<IReadOnlyList<LevelResponse>>, ICacheableQuery
{
    public string CacheKey => "catalog:levels";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

public sealed class GetLevelsQueryHandler : IRequestHandler<GetLevelsQuery, IReadOnlyList<LevelResponse>>
{
    private readonly IProgressionCatalog _catalog;
    public GetLevelsQueryHandler(IProgressionCatalog catalog) => _catalog = catalog;

    public Task<IReadOnlyList<LevelResponse>> Handle(GetLevelsQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LevelResponse>>(_catalog.Levels.Levels.Select(l => l.ToResponse()).ToList());
}
