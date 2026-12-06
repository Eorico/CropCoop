using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Security;

// Who an access token is issued for: the claims that go into it.
public sealed record AuthSubject(Guid UserId, string Email, Role Role, Guid? SectionId);
