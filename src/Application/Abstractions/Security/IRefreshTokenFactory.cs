namespace Application.Abstractions.Security;

// A new refresh token: the secret goes to the client once; only its hash is stored.
public sealed record RefreshTokenSecret(string Token, string Hash, DateTime ExpiresAtUtc);

public interface IRefreshTokenFactory
{
    RefreshTokenSecret Create(DateTime nowUtc);
    string Hash(string token);
}
