namespace Application.Features.Identity.DTOs;

public sealed record SectionSummary(Guid Id, string Name);

// Section and Points are set for learners only.
public sealed record MeResponse(
    Guid Id,
    string Name,
    string Email,
    string Role,
    SectionSummary? Section,
    int? Points);
