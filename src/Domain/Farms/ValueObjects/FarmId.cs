namespace Domain.Farms.ValueObjects;

public readonly record struct FarmId(Guid Value)
{
    public static FarmId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}