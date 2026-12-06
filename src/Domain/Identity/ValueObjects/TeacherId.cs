namespace Domain.Identity.ValueObjects;

public readonly record struct TeacherId(Guid Value)
{
    public static TeacherId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
