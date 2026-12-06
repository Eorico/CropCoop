using Application.Abstractions.Security;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Security;

// Uses ASP.NET Core Identity's PBKDF2 hasher.
public sealed class PasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<object> _inner = new();
    private static readonly object Dummy = new();

    public string Hash(string password) => _inner.HashPassword(Dummy, password);

    public bool Verify(string password, string passwordHash) =>
        _inner.VerifyHashedPassword(Dummy, passwordHash, password)
            != PasswordVerificationResult.Failed;
}
