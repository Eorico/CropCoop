using Application.Abstractions.Caching;
using MediatR;

namespace Application.Behaviors.Caching;

// Cache-aside for queries marked ICacheableQuery; everything else passes through.
public sealed class CachingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private readonly ICacheService _cache;
    public CachingBehavior(ICacheService cache) => _cache = cache;

    public Task<TResponse> Handle(TRequest request,
        RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not ICacheableQuery query)
            return next();

        return _cache.GetOrCreateAsync(query.CacheKey, _ => next(), query.Expiration, ct);
    }
}
