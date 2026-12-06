using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ISectionRepository
{
    Task<Section?> GetByIdAsync(SectionId id, CancellationToken ct);
    Task<Section?> GetByJoinCodeAsync(JoinCode code, CancellationToken ct);
    Task<bool> JoinCodeExistsAsync(JoinCode code, CancellationToken ct);
    Task<IReadOnlyList<Section>> ListByTeacherAsync(TeacherId teacherId, CancellationToken ct);
    Task AddAsync(Section section, CancellationToken ct);
}
