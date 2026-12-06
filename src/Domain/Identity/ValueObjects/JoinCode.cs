using System.Security.Cryptography;
using Domain.Common;

namespace Domain.Identity.ValueObjects;

// The short code a teacher shares so learners can join their section.
// Uppercase letters and digits, without look-alikes (0/O, 1/I/L).
public sealed class JoinCode : ValueObject
{
    public const int Length = 8;
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public string Value { get; }

    private JoinCode(string value) => Value = value;

    public static JoinCode New() =>
        new(RandomNumberGenerator.GetString(Alphabet, Length));

    public static JoinCode Create(string input)
    {
        var value = (input ?? string.Empty).Trim().ToUpperInvariant();
        if (value.Length != Length || value.Any(c => !Alphabet.Contains(c)))
            throw new DomainException("Join code is not valid.");
        return new JoinCode(value);
    }

    public static bool TryCreate(string input, out JoinCode? code)
    {
        try { code = Create(input); return true; }
        catch (DomainException) { code = null; return false; }
    }

    protected override IEnumerable<object?> GetEqualityComponents() { yield return Value; }
    public override string ToString() => Value;
}
