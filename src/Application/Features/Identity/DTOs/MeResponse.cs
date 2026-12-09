namespace Application.Features.Identity.DTOs;

public sealed record SectionSummary(Guid Id, string Name);

// Section, Points and Level are set for learners only. Points come from the ledger.
public sealed record MeResponse(
    Guid Id,
    string Name,
    string Email,
    string Role,
    SectionSummary? Section,
    int? Points,
    int? Level = null);
