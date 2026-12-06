using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Commands.Register;

public sealed class RegisterCommandHandler
    : IRequestHandler<RegisterCommand, Result<AuthResponse>>
{
    private readonly AccountDirectory _accounts;
    private readonly ILearnerRepository _learners;
    private readonly ISectionRepository _sections;
    private readonly IPasswordHasher _passwordHasher;
    private readonly AuthTokenIssuer _tokens;

    public RegisterCommandHandler(AccountDirectory accounts, ILearnerRepository learners,
        ISectionRepository sections, IPasswordHasher passwordHasher, AuthTokenIssuer tokens)
    {
        _accounts = accounts;
        _learners = learners;
        _sections = sections;
        _passwordHasher = passwordHasher;
        _tokens = tokens;
    }

    public async Task<Result<AuthResponse>> Handle(RegisterCommand cmd, CancellationToken ct)
    {
        if (!JoinCode.TryCreate(cmd.SectionCode, out var code))
            return IdentityErrors.InvalidJoinCode;

        var section = await _sections.GetByJoinCodeAsync(code!, ct);
        if (section is null)
            return IdentityErrors.InvalidJoinCode;

        var email = Email.Create(cmd.Email);
        if (await _accounts.EmailInUseAsync(email, ct))
            return IdentityErrors.EmailTaken;

        var learner = Learner.Register(cmd.Name, section.Id, email, _passwordHasher.Hash(cmd.Password));
        await _learners.AddAsync(learner, ct);

        return await _tokens.IssueAsync(Account.From(learner), ct);
    }
}
