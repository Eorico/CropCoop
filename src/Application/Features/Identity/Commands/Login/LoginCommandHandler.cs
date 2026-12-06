using Application.Abstractions.Security;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Commands.Login;

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, Result<AuthResponse>>
{
    private readonly AccountDirectory _accounts;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AuthTokenIssuer _tokens;

    public LoginCommandHandler(AccountDirectory accounts, IPasswordHasher passwordHasher, AuthTokenIssuer tokens)
    {
        _accounts = accounts;
        _passwordHasher = passwordHasher;
        _tokens = tokens;
    }

    public async Task<Result<AuthResponse>> Handle(LoginCommand cmd, CancellationToken ct)
    {
        Account? account = null;
        if (Email.TryCreate(cmd.Email, out var email))
            account = await _accounts.FindByEmailAsync(email!, ct);

        if (account is null)
        {
            // Hash anyway so an unknown email takes about as long as a wrong password.
            _passwordHasher.Hash(cmd.Password);
            return IdentityErrors.InvalidCredentials;
        }

        if (!_passwordHasher.Verify(cmd.Password, account.PasswordHash))
            return IdentityErrors.InvalidCredentials;

        return await _tokens.IssueAsync(account, ct);
    }
}
