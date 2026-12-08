namespace Domain.Farms.ValueObjects;

public readonly record struct PlotId(Guid Value)
{
    public static PlotId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}