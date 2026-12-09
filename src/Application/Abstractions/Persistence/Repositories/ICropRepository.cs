using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ICropRepository
{
    Task<Crop?> GetByIdAsync(CropId id, CancellationToken ct);

    // Crops still in the ground (not harvested), oldest first.
    Task<IReadOnlyList<Crop>> ListActiveByOwnerAsync(LearnerId ownerId, CancellationToken ct);

    // Crops the learner has harvested, oldest harvest first.
    Task<IReadOnlyList<Crop>> ListHarvestedByOwnerAsync(LearnerId ownerId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the plot already has a growing crop.
    Task AddAsync(Crop crop, CancellationToken ct);

    // Saves only if nobody saved this crop since it was loaded; otherwise ConcurrencyConflictException.
    Task UpdateAsync(Crop crop, CancellationToken ct);

    // Only used to undo a planting whose plot could not be claimed.
    Task DeleteAsync(CropId id, CancellationToken ct);
}
