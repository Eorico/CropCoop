using Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;

namespace Infrastructure.Caching;

// L1 in-memory now; add a Redis L2 later without changing callers.
public sealed class HybridCacheService : ICacheService
{
    private readonly HybridCache _cache;
    public HybridCacheService(HybridCache cache) => _cache = cache;

    public async Task<T> GetOrCreateAsync<T>(string key,
        Func<CancellationToken, Task<T>> factory, TimeSpan? ttl = null, CancellationToken ct = default)
        => await _cache.GetOrCreateAsync(key,
            async token => await factory(token),
            ttl is null ? null : new HybridCacheEntryOptions { Expiration = ttl },
            cancellationToken: ct);

    public async Task RemoveAsync(string key, CancellationToken ct = default)
        => await _cache.RemoveAsync(key, ct);
}
