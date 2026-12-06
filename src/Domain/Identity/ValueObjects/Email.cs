using Domain.Common;

namespace Domain.Identity.ValueObjects;

public sealed class Email : ValueObject
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Create(string input)
    {
        var value = (input ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(value) || !value.Contains('@'))
            throw new DomainException("A valid email is required.");
        return new Email(value);
    }

    public static bool TryCreate(string input, out Email? email)
    {
        try { email = Create(input); return true; }
        catch (DomainException) { email = null; return false; }
    }

    protected override IEnumerable<object?> GetEqualityComponents() { yield return Value; }
    public override string ToString() => Value;
}
