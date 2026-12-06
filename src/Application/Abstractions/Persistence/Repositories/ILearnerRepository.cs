using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ILearnerRepository
{
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct);
    Task<Learner?> GetByEmailAsync(string email, CancellationToken ct);
    Task<Learner?> GetByIdAsync(LearnerId id, CancellationToken ct);
    Task<IReadOnlyList<Learner>> ListBySectionAsync(SectionId sectionId, CancellationToken ct);
    Task AddAsync(Learner learner, CancellationToken ct);
}
