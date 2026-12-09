namespace Domain.Poultry.ValueObjects;

public readonly record struct CoopId(Guid Value)
{
    public static CoopId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public readonly record struct ChickenId(Guid Value)
{
    public static ChickenId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
