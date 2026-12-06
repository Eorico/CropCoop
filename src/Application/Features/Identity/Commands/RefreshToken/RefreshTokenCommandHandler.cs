using Application.Abstractions.Security;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Features.Identity.Commands.RefreshToken;

// Rotation with reuse detection: each refresh token works once. Presenting a token that was
// already used (or revoked) means it may have been stolen, so the whole login family is revoked.
public sealed class RefreshTokenCommandHandler
    : IRequestHandler<RefreshTokenCommand, Result<AuthResponse>>
{
    private readonly IRefreshTokenFactory _factory;
    private readonly IRefreshTokenStore _store;
    private readonly AccountDirectory _accounts;
    private readonly AuthTokenIssuer _tokens;
    private readonly TimeProvider _time;
    private readonly ILogger<RefreshTokenCommandHandler> _logger;

    public RefreshTokenCommandHandler(IRefreshTokenFactory factory, IRefreshTokenStore store,
        AccountDirectory accounts, AuthTokenIssuer tokens, TimeProvider time,
        ILogger<RefreshTokenCommandHandler> logger)
    {
        _factory = factory;
        _store = store;
        _accounts = accounts;
        _tokens = tokens;
        _time = time;
        _logger = logger;
    }

    public async Task<Result<AuthResponse>> Handle(RefreshTokenCommand cmd, CancellationToken ct)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var presentedHash = _factory.Hash(cmd.RefreshToken);
        var next = _factory.Create(now);

        var consumed = await _store.TryConsumeAsync(presentedHash, next.Hash, now, ct);
        if (consumed is null)
        {
            await RevokeFamilyIfReusedAsync(presentedHash, now, ct);
            return IdentityErrors.InvalidRefreshToken;
        }

        var account = await _accounts.FindByIdAsync(consumed.UserId, consumed.Role, ct);
        if (account is null)
        {
            await _store.RevokeFamilyAsync(consumed.FamilyId, now, ct);
            return IdentityErrors.InvalidRefreshToken;
        }

        return await _tokens.IssueAsync(account, ct, consumed.FamilyId, next);
    }

    private async Task RevokeFamilyIfReusedAsync(string tokenHash, DateTime now, CancellationToken ct)
    {
        var existing = await _store.GetByHashAsync(tokenHash, ct);
        if (existing is null || (existing.ReplacedByHash is null && existing.RevokedAtUtc is null))
            return;   // unknown or simply expired: nothing to revoke

        _logger.LogWarning("Refresh token reuse detected for user {UserId}; revoking token family {FamilyId}",
            existing.UserId, existing.FamilyId);
        await _store.RevokeFamilyAsync(existing.FamilyId, now, ct);
    }
}
