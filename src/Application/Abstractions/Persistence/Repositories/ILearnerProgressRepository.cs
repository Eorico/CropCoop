using Application.Features.Reporting.Common;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

// The learner_progress read model: one document per learner, rebuilt from the source records.
public interface ILearnerProgressRepository
{
    Task<LearnerProgress?> GetAsync(LearnerId learnerId, CancellationToken ct);
    Task<IReadOnlyList<LearnerProgress>> ListBySectionAsync(SectionId sectionId, CancellationToken ct);

    // Stores the projection unless a newer one (higher Generation) is already stored.
    Task SaveAsync(LearnerProgress progress, CancellationToken ct);
}
