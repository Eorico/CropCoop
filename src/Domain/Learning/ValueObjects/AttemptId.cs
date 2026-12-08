namespace Domain.Learning.ValueObjects;

public readonly record struct AttemptId(Guid Value)
{
    public static AttemptId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}
