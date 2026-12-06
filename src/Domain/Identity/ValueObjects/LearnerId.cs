namespace Domain.Identity.ValueObjects;

public readonly record struct LearnerId(Guid Value)
{
    public static LearnerId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
