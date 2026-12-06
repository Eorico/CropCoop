using System.Security.Cryptography;
using System.Text;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using MediatR;
using Microsoft.Extensions.Options;

namespace Application.Features.Identity.Commands.RegisterTeacher;

public sealed class RegisterTeacherCommandHandler
    : IRequestHandler<RegisterTeacherCommand, Result<AuthResponse>>
{
    private readonly AccountDirectory _accounts;
    private readonly ITeacherRepository _teachers;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AuthTokenIssuer _tokens;
    private readonly IdentityOptions _options;

    public RegisterTeacherCommandHandler(AccountDirectory accounts, ITeacherRepository teachers,
        IPasswordHasher passwordHasher, AuthTokenIssuer tokens, IOptions<IdentityOptions> options)
    {
        _accounts = accounts;
        _teachers = teachers;
        _passwordHasher = passwordHasher;
        _tokens = tokens;
        _options = options.Value;
    }

    public async Task<Result<AuthResponse>> Handle(RegisterTeacherCommand cmd, CancellationToken ct)
    {
        if (!InviteCodeMatches(cmd.InviteCode))
            return IdentityErrors.InvalidInviteCode;

        var email = Email.Create(cmd.Email);
        if (await _accounts.EmailInUseAsync(email, ct))
            return IdentityErrors.EmailTaken;

        var teacher = Teacher.Register(cmd.Name, email, _passwordHasher.Hash(cmd.Password));
        await _teachers.AddAsync(teacher, ct);

        return await _tokens.IssueAsync(Account.From(teacher), ct);
    }

    // Constant-time compare; an unset invite code disables teacher sign-up entirely.
    private bool InviteCodeMatches(string supplied)
    {
        var expected = _options.TeacherInviteCode;
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrEmpty(supplied)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(expected));
    }
}
