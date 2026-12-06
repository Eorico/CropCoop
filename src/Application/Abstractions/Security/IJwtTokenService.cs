namespace Application.Abstractions.Security;

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

public interface IJwtTokenService
{
    AccessToken CreateAccessToken(AuthSubject subject);
}
