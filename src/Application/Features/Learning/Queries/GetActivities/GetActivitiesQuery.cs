using Application.Abstractions.Catalog;
using Application.Behaviors.Caching;
using Application.Features.Learning.DTOs;
using MediatR;

namespace Application.Features.Learning.Queries.GetActivities;

// The activity list. Any signed-in user may read it; cached (catalog content).
public sealed record GetActivitiesQuery : IRequest<IReadOnlyList<ActivitySummaryResponse>>, ICacheableQuery
{
    public string CacheKey => "catalog:activities";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}

public sealed class GetActivitiesQueryHandler : IRequestHandler<GetActivitiesQuery, IReadOnlyList<ActivitySummaryResponse>>
{
    private readonly IActivityCatalog _catalog;
    public GetActivitiesQueryHandler(IActivityCatalog catalog) => _catalog = catalog;

    public Task<IReadOnlyList<ActivitySummaryResponse>> Handle(GetActivitiesQuery query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ActivitySummaryResponse>>(_catalog.All.Select(a => a.ToSummary()).ToList());
}
