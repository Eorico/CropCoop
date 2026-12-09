using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface IAttemptSessionRepository
{
    Task<AttemptSession?> GetByIdAsync(AttemptId id, CancellationToken ct);

    // The learner's unfinished attempt at this activity, if any (there is at most one).
    Task<AttemptSession?> FindOpenAsync(LearnerId learnerId, string activityCode, CancellationToken ct);

    // Every finished attempt by the learner, oldest first.
    Task<IReadOnlyList<AttemptSession>> ListCompletedAsync(LearnerId learnerId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if an open attempt at this activity already exists.
    Task AddAsync(AttemptSession attempt, CancellationToken ct);

    // Saves only if nobody saved this attempt since it was loaded; otherwise ConcurrencyConflictException.
    Task UpdateAsync(AttemptSession attempt, CancellationToken ct);
}
