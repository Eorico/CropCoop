using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Missions.Entities;
using Domain.Missions.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface IMissionRepository
{
    Task<Mission?> GetByIdAsync(MissionId id, CancellationToken ct);

    // Newest first.
    Task<IReadOnlyList<Mission>> ListBySectionAsync(SectionId sectionId, CancellationToken ct);

    Task AddAsync(Mission mission, CancellationToken ct);

    // Saves only if nobody saved this mission since it was loaded; otherwise ConcurrencyConflictException.
    Task UpdateAsync(Mission mission, CancellationToken ct);
}

public interface IMissionCompletionRepository
{
    Task<MissionCompletion?> GetAsync(MissionId missionId, LearnerId learnerId, CancellationToken ct);
    Task<IReadOnlyList<MissionCompletion>> ListByLearnerAsync(LearnerId learnerId, CancellationToken ct);
    Task<IReadOnlyList<MissionCompletion>> ListByMissionAsync(MissionId missionId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already completed this mission.
    Task AddAsync(MissionCompletion completion, CancellationToken ct);
}

public interface ILearnerBadgeRepository
{
    Task<IReadOnlyList<LearnerBadge>> ListAsync(LearnerId learnerId, CancellationToken ct);
    Task<LearnerBadge?> GetAsync(LearnerId learnerId, string badgeCode, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already has this badge.
    Task AddAsync(LearnerBadge badge, CancellationToken ct);
}
