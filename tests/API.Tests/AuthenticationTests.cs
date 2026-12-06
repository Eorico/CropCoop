using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Application.Features.Identity.DTOs;
using Microsoft.IdentityModel.Tokens;

namespace API.Tests;

public class AuthenticationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthenticationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(AuthResponse Teacher, SectionResponse Section)> TeacherWithSectionAsync()
    {
        var teacher = await _client.SignUpTeacherAsync();
        return (teacher, await _client.CreateSectionAsync(teacher.AccessToken));
    }

    [Fact]
    public async Task Learner_signs_up_with_join_code_and_password_is_stored_hashed()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var email = $"juan-{Guid.NewGuid():N}@example.com";

        var auth = await _client.SignUpLearnerAsync(section.JoinCode, email);

        Assert.Equal("Learner", auth.User.Role);
        var stored = _factory.Learners.Items.Single(l => l.Email.Value == email);
        Assert.Equal(section.Id, stored.SectionId.Value);
        Assert.NotEqual("secret123", stored.PasswordHash);
    }

    [Fact]
    public async Task Duplicate_email_returns_409()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        await _client.SignUpLearnerAsync(section.JoinCode, email);

        var again = await _client.SignUpLearnerRawAsync(section.JoinCode, email);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var body = await again.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Identity.EmailTaken", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unknown_join_code_returns_404()
    {
        var response = await _client.SignUpLearnerRawAsync("ABCDEFGH", $"x-{Guid.NewGuid():N}@example.com");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Teacher_signup_with_wrong_invite_code_returns_403()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register/teacher", new
        {
            name = "Not A Teacher", email = $"fake-{Guid.NewGuid():N}@example.com",
            password = "teacher-pass-1", inviteCode = "wrong"
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Login_succeeds_with_right_password_and_fails_with_wrong_one()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var email = $"login-{Guid.NewGuid():N}@example.com";
        await _client.SignUpLearnerAsync(section.JoinCode, email);

        var ok = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "secret123" });
        var bad = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "nope-nope" });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
    }

    [Fact]
    public async Task Me_rejects_missing_garbage_and_expired_tokens()
    {
        var missing = await _client.GetWithTokenAsync("/api/v1/me", null);
        var garbage = await _client.GetWithTokenAsync("/api/v1/me", "not.a.jwt");
        var expired = await _client.GetWithTokenAsync("/api/v1/me", ExpiredToken());
        var wrongKey = await _client.GetWithTokenAsync("/api/v1/me", TokenSignedWith(new string('x', 40)));

        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKey.StatusCode);
    }

    [Fact]
    public async Task Me_returns_learner_profile_with_section_and_points()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);

        var response = await _client.GetWithTokenAsync("/api/v1/me", learner.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = (await response.Content.ReadFromJsonAsync<MeResponse>())!;
        Assert.Equal(learner.User.Id, me.Id);
        Assert.Equal(section.Id, me.Section!.Id);
        Assert.Equal(0, me.Points);
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_the_family()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var first = await _client.SignUpLearnerAsync(section.JoinCode);

        var rotated = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first.RefreshToken });
        var second = (await rotated.Content.ReadFromJsonAsync<AuthResponse>())!;
        var replay = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first.RefreshToken });
        var afterReuse = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = second.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_ends_the_login()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var auth = await _client.SignUpLearnerAsync(section.JoinCode);

        var logout = await _client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = auth.RefreshToken });
        var refresh = await _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = auth.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_tokens_are_stored_only_as_hashes()
    {
        var (_, section) = await TeacherWithSectionAsync();
        var auth = await _client.SignUpLearnerAsync(section.JoinCode);

        Assert.DoesNotContain(_factory.RefreshTokens.Items.Keys, k => k == auth.RefreshToken);
    }

    private static string ExpiredToken() => BuildToken(ApiFactory.SigningKey,
        notBefore: DateTime.UtcNow.AddMinutes(-30), expires: DateTime.UtcNow.AddMinutes(-10));

    private static string TokenSignedWith(string key) => BuildToken(key,
        notBefore: DateTime.UtcNow.AddMinutes(-1), expires: DateTime.UtcNow.AddMinutes(10));

    private static string BuildToken(string key, DateTime notBefore, DateTime expires)
    {
        var token = new JwtSecurityToken(
            issuer: "CropCoop", audience: "CropCoop.Clients",
            claims: new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Learner") },
            notBefore: notBefore, expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
