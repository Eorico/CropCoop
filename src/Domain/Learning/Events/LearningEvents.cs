using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;

namespace Domain.Learning.Events;

public sealed record DecisionAnswered(AttemptId AttemptId, LearnerId LearnerId, DecisionResponse Response) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record AttemptCompleted(AttemptId AttemptId, LearnerId LearnerId, string ActivityCode, int Score, int MaxScore) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
