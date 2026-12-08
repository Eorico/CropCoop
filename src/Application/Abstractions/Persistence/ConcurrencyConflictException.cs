namespace Application.Abstractions.Persistence;

// Thrown when saving an aggregate whose stored version changed since it was loaded
// (another request saved it first). Mapped to HTTP 409; the client can reload and retry.
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}
