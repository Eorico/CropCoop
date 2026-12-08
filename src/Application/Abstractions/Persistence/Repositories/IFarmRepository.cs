using Domain.Farms.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface IFarmRepository
{
    Task<Farm?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already has a farm.
    Task AddAsync(Farm farm, CancellationToken ct);

    // Saves only if nobody else saved the farm since it was loaded;
    // otherwise throws ConcurrencyConflictException.
    Task UpdateAsync(Farm farm, CancellationToken ct);
}
