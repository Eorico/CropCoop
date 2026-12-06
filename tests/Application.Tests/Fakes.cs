using Application.Abstractions.Caching;
using Application.Abstractions.Security;

namespace Application.Tests;

internal sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hashed:" + password;
    public bool Verify(string password, string passwordHash) => passwordHash == "hashed:" + password;
}

internal sealed class FakeTokenService : IJwtTokenService
{
    public AccessToken CreateAccessToken(AuthSubject subject) =>
        new($"access-{subject.UserId}-{subject.Role}", DateTime.UtcNow.AddMinutes(15));
}

// Predictable refresh tokens: "rt-1", "rt-2", ... hashed as "h(rt-1)".
internal sealed class FakeRefreshTokenFactory : IRefreshTokenFactory
{
    private int _next;
    public RefreshTokenSecret Create(DateTime nowUtc)
    {
        var token = $"rt-{Interlocked.Increment(ref _next)}";
        return new RefreshTokenSecret(token, Hash(token), nowUtc.AddDays(7));
    }
    public string Hash(string token) => $"h({token})";
}

internal sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; init; }
    public string? Role { get; init; }
    public Guid? SectionId { get; init; }
    public bool IsAuthenticated { get; init; }
}

internal sealed class DictionaryCache : ICacheService
{
    private readonly Dictionary<string, object?> _items = new();

    public async Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory,
        TimeSpan? ttl = null, CancellationToken ct = default)
    {
        if (_items.TryGetValue(key, out var hit)) return (T)hit!;
        var value = await factory(ct);
        _items[key] = value;
        return value;
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _items.Remove(key);
        return Task.CompletedTask;
    }
}
