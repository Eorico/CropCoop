namespace Domain.Crops.ValueObjects;

public readonly record struct CropId(Guid Value)
{
    public static CropId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
