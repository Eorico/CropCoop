using System.Security.Cryptography;
using System.Text;
using Application.Abstractions.Security;
using Microsoft.Extensions.Options;

namespace Infrastructure.Security;

// 256-bit random refresh tokens. Stored as a SHA-256 hash, so a database leak exposes no usable token.
public sealed class RefreshTokenFactory : IRefreshTokenFactory
{
    private const int TokenBytes = 32;
    private readonly JwtOptions _options;

    public RefreshTokenFactory(IOptions<JwtOptions> options) => _options = options.Value;

    public RefreshTokenSecret Create(DateTime nowUtc)
    {
        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));
        return new RefreshTokenSecret(token, Hash(token), nowUtc.AddDays(_options.RefreshTokenDays));
    }

    public string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
