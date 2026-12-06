using Application.Abstractions.Security;
using Application.Features.Identity.DTOs;

namespace Application.Features.Identity.Common;

// Issues the access + refresh token pair for every sign-in path (register, login, refresh).
public sealed class AuthTokenIssuer
{
    private readonly IJwtTokenService _jwt;
    private readonly IRefreshTokenFactory _refreshTokens;
    private readonly IRefreshTokenStore _store;
    private readonly TimeProvider _time;

    public AuthTokenIssuer(IJwtTokenService jwt, IRefreshTokenFactory refreshTokens,
        IRefreshTokenStore store, TimeProvider time)
    {
        _jwt = jwt;
        _refreshTokens = refreshTokens;
        _store = store;
        _time = time;
    }

    // familyId: null starts a new login family; a value continues one during refresh.
    // refresh: the token already reserved by a rotation, or null to create one.
    public async Task<AuthResponse> IssueAsync(Account account, CancellationToken ct,
        Guid? familyId = null, RefreshTokenSecret? refresh = null)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var access = _jwt.CreateAccessToken(account.ToSubject());
        refresh ??= _refreshTokens.Create(now);

        await _store.AddAsync(new RefreshTokenRecord(
            refresh.Hash, account.Id, account.Role, familyId ?? Guid.NewGuid(), now, refresh.ExpiresAtUtc), ct);

        return new AuthResponse(access.Token, access.ExpiresAtUtc,
            refresh.Token, refresh.ExpiresAtUtc, account.ToSummary());
    }
}
