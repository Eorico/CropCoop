namespace Application.Abstractions.Security;

// The authenticated caller, taken from the validated access token (never from the request body).
public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Role { get; }
    Guid? SectionId { get; }
    bool IsAuthenticated { get; }
}
