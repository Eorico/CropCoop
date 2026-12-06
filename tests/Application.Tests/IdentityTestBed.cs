using Application.Features.Identity;
using Application.Features.Identity.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TestSupport;

namespace Application.Tests;

// Wires the identity handlers to in-memory stores, the way DI does in the app.
internal sealed class IdentityTestBed
{
    public const string InviteCode = "let-me-teach";

    public InMemoryLearnerRepository Learners { get; } = new();
    public InMemoryTeacherRepository Teachers { get; } = new();
    public InMemorySectionRepository Sections { get; } = new();
    public InMemoryRefreshTokenStore RefreshTokens { get; } = new();
    public FakeRefreshTokenFactory RefreshFactory { get; } = new();
    public FakePasswordHasher Hasher { get; } = new();
    public ManualClock Clock { get; } = new();
    public IOptions<IdentityOptions> Options { get; set; } =
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions { TeacherInviteCode = InviteCode });

    public AccountDirectory Accounts => new(Learners, Teachers);
    public AuthTokenIssuer Issuer => new(new FakeTokenService(), RefreshFactory, RefreshTokens, Clock);

    public Features.Identity.Commands.Register.RegisterCommandHandler Register() =>
        new(Accounts, Learners, Sections, Hasher, Issuer);

    public Features.Identity.Commands.RegisterTeacher.RegisterTeacherCommandHandler RegisterTeacher() =>
        new(Accounts, Teachers, Hasher, Issuer, Options);

    public Features.Identity.Commands.Login.LoginCommandHandler Login() =>
        new(Accounts, Hasher, Issuer);

    public Features.Identity.Commands.RefreshToken.RefreshTokenCommandHandler Refresh() =>
        new(RefreshFactory, RefreshTokens, Accounts, Issuer, Clock,
            NullLogger<Features.Identity.Commands.RefreshToken.RefreshTokenCommandHandler>.Instance);

    public Features.Identity.Commands.Logout.LogoutCommandHandler Logout() =>
        new(RefreshFactory, RefreshTokens, Clock);

    public Section AddSection(TeacherId? owner = null)
    {
        var section = Section.Create("BTVTED 4A", owner ?? TeacherId.New(), JoinCode.New());
        Sections.Items.Add(section);
        return section;
    }

    public Teacher AddTeacher(string email = "ana@example.com")
    {
        var teacher = Teacher.Register("Ana", Email.Create(email), Hasher.Hash("teacher-pass"));
        Teachers.Items.Add(teacher);
        return teacher;
    }
}
