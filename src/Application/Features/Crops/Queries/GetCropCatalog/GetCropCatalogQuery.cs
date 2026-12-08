using Application.Behaviors.Caching;
using Application.Features.Crops.DTOs;
using MediatR;

namespace Application.Features.Crops.Queries.GetCropCatalog;

// The crops a learner can plant. Any signed-in user may read it; it is cached.
public sealed record GetCropCatalogQuery : IRequest<IReadOnlyList<CropDefinitionResponse>>, ICacheableQuery
{
    public string CacheKey => "catalog:crops";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(30);
}
