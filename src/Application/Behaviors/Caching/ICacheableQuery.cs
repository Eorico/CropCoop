namespace Application.Behaviors.Caching;

// A read-only query whose result may be cached. Never use on anything that gates
// an authoritative change (point spends, inventory consumes, harvest eligibility).
public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan? Expiration { get; }
}
