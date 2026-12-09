using Domain.Identity.ValueObjects;
using Domain.Inventory.Entities;

namespace Application.Abstractions.Persistence.Repositories;

public interface IInventoryRepository
{
    Task<LearnerInventory?> GetAsync(LearnerId learnerId, CancellationToken ct);

    // Throws UniqueConstraintViolationException if the learner already has an inventory.
    Task AddAsync(LearnerInventory inventory, CancellationToken ct);

    // Saves only if nobody saved this inventory since it was loaded; otherwise ConcurrencyConflictException.
    Task UpdateAsync(LearnerInventory inventory, CancellationToken ct);
}
