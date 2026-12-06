namespace Application.Abstractions.Persistence;

// Thrown by a repository when a write breaks a unique index (e.g. two sign-ups with the
// same email at the same moment). Mapped to HTTP 409.
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException(string message, Exception? inner = null) : base(message, inner) { }
}
