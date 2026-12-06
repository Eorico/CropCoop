namespace Domain.Common;

// Thrown when a domain invariant is violated. Mapped to HTTP 400 at the API edge.
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
