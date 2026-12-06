using System.IdentityModel.Tokens.Jwt;
using Application.Abstractions.Security;
using Domain.Identity.ValueObjects;
using Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

public class SecurityAdapterTests
{
    private static readonly IOptions<JwtOptions> Jwt = Options.Create(new JwtOptions
    {
        Issuer = "CropCoop", Audience = "CropCoop.Clients",
        SigningKey = new string('k', 32), AccessTokenMinutes = 15, RefreshTokenDays = 7
    });

    [Fact]
    public void Password_hash_is_not_plaintext_and_verifies()
    {
        var hasher = new PasswordHasher();

        var hash = hasher.Hash("secret123");

        Assert.NotEqual("secret123", hash);
        Assert.DoesNotContain("secret123", hash);
        Assert.True(hasher.Verify("secret123", hash));
        Assert.False(hasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void Same_password_hashes_differently_each_time()
    {
        var hasher = new PasswordHasher();
        Assert.NotEqual(hasher.Hash("secret123"), hasher.Hash("secret123"));   // salted
    }

    [Fact]
    public void Access_token_carries_subject_role_and_section()
    {
        var subject = new AuthSubject(Guid.NewGuid(), "juan@example.com", Role.Learner, Guid.NewGuid());

        var issued = new JwtTokenService(Jwt, TimeProvider.System).CreateAccessToken(subject);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(issued.Token);

        Assert.Equal(subject.UserId.ToString(), token.Subject);
        Assert.Contains(token.Claims, c => c.Type == JwtTokenService.RoleClaim && c.Value == "Learner");
        Assert.Contains(token.Claims, c => c.Type == JwtTokenService.SectionIdClaim && c.Value == subject.SectionId.ToString());
        Assert.InRange(issued.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));
    }

    [Fact]
    public void Teacher_token_has_no_section_claim()
    {
        var subject = new AuthSubject(Guid.NewGuid(), "ana@example.com", Role.Teacher, null);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(
            new JwtTokenService(Jwt, TimeProvider.System).CreateAccessToken(subject).Token);

        Assert.DoesNotContain(token.Claims, c => c.Type == JwtTokenService.SectionIdClaim);
    }

    [Fact]
    public void Refresh_tokens_are_random_and_only_the_hash_is_meant_for_storage()
    {
        var factory = new RefreshTokenFactory(Jwt);
        var now = DateTime.UtcNow;

        var a = factory.Create(now);
        var b = factory.Create(now);

        Assert.NotEqual(a.Token, b.Token);
        Assert.NotEqual(a.Token, a.Hash);
        Assert.Equal(a.Hash, factory.Hash(a.Token));   // deterministic lookup
        Assert.Equal(now.AddDays(7), a.ExpiresAtUtc);
        Assert.True(a.Token.Length >= 43);              // 256 bits, base64url
    }
}
