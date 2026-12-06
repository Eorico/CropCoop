using Application.Features.Identity.Commands.Register;
using Application.Features.Identity.Commands.RegisterTeacher;
using Application.Features.Identity.Validators;
using Domain.Common;

namespace Application.Tests;

public class RegisterCommandHandlerTests
{
    private readonly IdentityTestBed _bed = new();

    private RegisterCommand Learner(string email = "juan@example.com", string? code = null) =>
        new("Juan", email, "secret123", code ?? _bed.AddSection().JoinCode.Value);

    [Fact]
    public async Task Learner_joins_the_section_of_the_code_with_hashed_password_and_tokens()
    {
        var section = _bed.AddSection();

        var result = await _bed.Register().Handle(
            new RegisterCommand("Juan", "juan@example.com", "secret123", section.JoinCode.Value), default);

        Assert.True(result.IsSuccess);
        var stored = Assert.Single(_bed.Learners.Items);
        Assert.Equal(section.Id, stored.SectionId);
        Assert.Equal("hashed:secret123", stored.PasswordHash);
        Assert.Equal("Learner", result.Value.User.Role);
        Assert.Single(_bed.RefreshTokens.Items);
        Assert.False(string.IsNullOrEmpty(result.Value.RefreshToken));
    }

    [Fact]
    public async Task Unknown_join_code_is_not_found()
    {
        var result = await _bed.Register().Handle(Learner(code: "ABCDEFGH"), default);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Empty(_bed.Learners.Items);
    }

    [Fact]
    public async Task Duplicate_learner_email_conflicts_regardless_of_case()
    {
        await _bed.Register().Handle(Learner("juan@example.com"), default);

        var result = await _bed.Register().Handle(Learner("JUAN@example.com"), default);

        Assert.Equal("Identity.EmailTaken", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Single(_bed.Learners.Items);
    }

    [Fact]
    public async Task Email_used_by_a_teacher_cannot_register_as_learner()
    {
        _bed.AddTeacher("shared@example.com");

        var result = await _bed.Register().Handle(Learner("shared@example.com"), default);

        Assert.Equal("Identity.EmailTaken", result.Error.Code);
    }

    [Fact]
    public async Task Teacher_signup_needs_the_right_invite_code()
    {
        var wrong = await _bed.RegisterTeacher().Handle(
            new RegisterTeacherCommand("Ana", "ana@example.com", "teacher-pass", "guess"), default);
        var right = await _bed.RegisterTeacher().Handle(
            new RegisterTeacherCommand("Ana", "ana@example.com", "teacher-pass", IdentityTestBed.InviteCode), default);

        Assert.Equal(ErrorType.Forbidden, wrong.Error.Type);
        Assert.True(right.IsSuccess);
        Assert.Equal("Teacher", right.Value.User.Role);
    }

    [Fact]
    public async Task Teacher_signup_is_disabled_when_no_invite_code_is_configured()
    {
        _bed.Options = Microsoft.Extensions.Options.Options.Create(new Features.Identity.IdentityOptions());

        var result = await _bed.RegisterTeacher().Handle(
            new RegisterTeacherCommand("Ana", "ana@example.com", "teacher-pass", ""), default);

        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.Empty(_bed.Teachers.Items);
    }

    [Theory]
    [InlineData("", "a@b.co", "secret123", "ABCDEFGH")]
    [InlineData("Juan", "not-an-email", "secret123", "ABCDEFGH")]
    [InlineData("Juan", "a@b.co", "short", "ABCDEFGH")]
    [InlineData("Juan", "a@b.co", "secret123", "")]
    public void Validator_rejects_bad_input(string name, string email, string password, string code)
    {
        var result = new RegisterCommandValidator().Validate(new RegisterCommand(name, email, password, code));
        Assert.False(result.IsValid);
    }
}
