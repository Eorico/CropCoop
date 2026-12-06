namespace Application.Behaviors.Authorization;

// The caller is signed in but not allowed to do this. Mapped to HTTP 403.
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message) { }
}
