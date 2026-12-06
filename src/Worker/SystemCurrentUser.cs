using Application.Abstractions.Security;

namespace Worker;

// Background jobs run without a signed-in user, so requests that need one are refused.
public sealed class SystemCurrentUser : ICurrentUser
{
    public Guid? UserId => null;
    public string? Role => null;
    public Guid? SectionId => null;
    public bool IsAuthenticated => false;
}
