using Application.Features.Identity.Commands.Login;
using Application.Features.Identity.Commands.Logout;
using Application.Features.Identity.Commands.RefreshToken;
using Application.Features.Identity.Commands.Register;
using Application.Features.Identity.DTOs;
using Domain.Common;

namespace Application.Tests;

public class LoginAndTokenTests
{
    private readonly IdentityTestBed _bed = new();

    private async Task<AuthResponse> SignUpLearnerAsync()
    {
        var code = _bed.AddSection().JoinCode.Value;
        var result = await _bed.Register().Handle(new RegisterCommand("Juan", "juan@example.com", "secret123", code), default);
        return result.Value;
    }

    [Fact]
    public async Task Login_with_correct_password_issues_tokens()
    {
        await SignUpLearnerAsync();

        var result = await _bed.Login().Handle(new LoginCommand("juan@example.com", "secret123"), default);

        Assert.True(result.IsSuccess);
        Assert.Equal("juan@example.com", result.Value.User.Email);
    }

    [Theory]
    [InlineData("juan@example.com", "wrong-password")]
    [InlineData("nobody@example.com", "secret123")]
    [InlineData("not-an-email", "secret123")]
    public async Task Login_failures_all_look_the_same(string email, string password)
    {
        await SignUpLearnerAsync();

        var result = await _bed.Login().Handle(new LoginCommand(email, password), default);

        Assert.Equal("Identity.InvalidCredentials", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task Teacher_can_log_in()
    {
        _bed.AddTeacher("ana@example.com");

        var result = await _bed.Login().Handle(new LoginCommand("ana@example.com", "teacher-pass"), default);

        Assert.Equal("Teacher", result.Value.User.Role);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_within_the_same_family()
    {
        var first = await SignUpLearnerAsync();

        var second = await _bed.Refresh().Handle(new RefreshTokenCommand(first.RefreshToken), default);

        Assert.True(second.IsSuccess);
        Assert.NotEqual(first.RefreshToken, second.Value.RefreshToken);
        Assert.Single(_bed.RefreshTokens.Items.Values.Select(t => t.FamilyId).Distinct());
    }

    [Fact]
    public async Task Reusing_a_refresh_token_revokes_the_whole_family()
    {
        var first = await SignUpLearnerAsync();
        var second = await _bed.Refresh().Handle(new RefreshTokenCommand(first.RefreshToken), default);

        var replay = await _bed.Refresh().Handle(new RefreshTokenCommand(first.RefreshToken), default);
        var afterTheft = await _bed.Refresh().Handle(new RefreshTokenCommand(second.Value.RefreshToken), default);

        Assert.Equal("Identity.InvalidRefreshToken", replay.Error.Code);
        Assert.True(afterTheft.IsFailure);   // the legitimate newer token is revoked too
        Assert.All(_bed.RefreshTokens.Items.Values, t => Assert.NotNull(t.RevokedAtUtc));
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected_without_revoking()
    {
        var first = await SignUpLearnerAsync();
        _bed.Clock.Advance(TimeSpan.FromDays(8));

        var result = await _bed.Refresh().Handle(new RefreshTokenCommand(first.RefreshToken), default);

        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.All(_bed.RefreshTokens.Items.Values, t => Assert.Null(t.RevokedAtUtc));
    }

    [Fact]
    public async Task Unknown_refresh_token_is_rejected()
    {
        var result = await _bed.Refresh().Handle(new RefreshTokenCommand("made-up"), default);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task Logout_revokes_the_login_so_refresh_fails()
    {
        var tokens = await SignUpLearnerAsync();

        await _bed.Logout().Handle(new LogoutCommand(tokens.RefreshToken), default);
        var result = await _bed.Refresh().Handle(new RefreshTokenCommand(tokens.RefreshToken), default);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Concurrent_refreshes_with_one_token_succeed_at_most_once()
    {
        var tokens = await SignUpLearnerAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            _bed.Refresh().Handle(new RefreshTokenCommand(tokens.RefreshToken), default)));

        Assert.True(results.Count(r => r.IsSuccess) <= 1);
    }
}
