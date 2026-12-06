using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Commands.CreateSection;

public sealed class CreateSectionCommandHandler
    : IRequestHandler<CreateSectionCommand, Result<SectionResponse>>
{
    private const int MaxCodeAttempts = 5;
    private readonly ISectionRepository _sections;
    private readonly ICurrentUser _currentUser;

    public CreateSectionCommandHandler(ISectionRepository sections, ICurrentUser currentUser)
    {
        _sections = sections;
        _currentUser = currentUser;
    }

    public async Task<Result<SectionResponse>> Handle(CreateSectionCommand cmd, CancellationToken ct)
    {
        var teacherId = new TeacherId(_currentUser.UserId!.Value);   // authorization behavior guarantees a teacher

        var code = await NewUniqueJoinCodeAsync(ct);
        var section = Section.Create(cmd.Name, teacherId, code);
        await _sections.AddAsync(section, ct);

        return new SectionResponse(section.Id.Value, section.Name, section.JoinCode.Value, section.CreatedAtUtc);
    }

    // Collisions are very unlikely (31^8 codes); the unique index is the final guard.
    private async Task<JoinCode> NewUniqueJoinCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            var code = JoinCode.New();
            if (!await _sections.JoinCodeExistsAsync(code, ct)) return code;
        }
        throw new InvalidOperationException("Could not generate a unique join code.");
    }
}
