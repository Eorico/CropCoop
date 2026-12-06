using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Security;

// One stored refresh token. Tokens issued from the same login share a FamilyId;
// each refresh consumes the current token and records which token replaced it.
public sealed record RefreshTokenRecord(
    string TokenHash,
    Guid UserId,
    Role Role,
    Guid FamilyId,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? RevokedAtUtc = null,
    string? ReplacedByHash = null);

public interface IRefreshTokenStore
{
    Task AddAsync(RefreshTokenRecord token, CancellationToken ct);

    // Atomically marks an active token as used (replaced by replacedByHash) and returns it.
    // Returns null when the token is unknown, expired, revoked or already used,
    // so two concurrent refreshes with the same token can never both succeed.
    Task<RefreshTokenRecord?> TryConsumeAsync(string tokenHash, string replacedByHash, DateTime nowUtc, CancellationToken ct);

    Task<RefreshTokenRecord?> GetByHashAsync(string tokenHash, CancellationToken ct);

    Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken ct);
}
