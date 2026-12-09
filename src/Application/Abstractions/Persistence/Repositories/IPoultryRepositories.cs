using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;
using Domain.Poultry.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ICoopRepository
{
    Task<Coop?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already has a coop.
    Task AddAsync(Coop coop, CancellationToken ct);

    // Version-checked; ConcurrencyConflictException if someone saved it since it was loaded.
    Task UpdateAsync(Coop coop, CancellationToken ct);
}

public interface IChickenRepository
{
    Task<Chicken?> GetByIdAsync(ChickenId id, CancellationToken ct);
    Task<IReadOnlyList<Chicken>> ListByOwnerAsync(LearnerId ownerId, CancellationToken ct);
    Task AddAsync(Chicken chicken, CancellationToken ct);

    // Version-checked; ConcurrencyConflictException if someone saved it since it was loaded.
    Task UpdateAsync(Chicken chicken, CancellationToken ct);
}
