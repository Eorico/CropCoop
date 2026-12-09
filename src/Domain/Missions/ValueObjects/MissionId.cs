namespace Domain.Missions.ValueObjects;

public readonly record struct MissionId(Guid Value)
{
    public static MissionId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
