namespace Application.Features.Identity.DTOs;

public sealed record SectionResponse(Guid Id, string Name, string JoinCode, DateTime CreatedAtUtc);

// Roster entry a teacher sees. Minimal personal data: no email.
public sealed record SectionLearnerResponse(Guid Id, string Name, int Points);
