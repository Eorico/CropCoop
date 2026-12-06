using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

public interface ITeacherRepository
{
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct);
    Task<Teacher?> GetByEmailAsync(string email, CancellationToken ct);
    Task<Teacher?> GetByIdAsync(TeacherId id, CancellationToken ct);
    Task AddAsync(Teacher teacher, CancellationToken ct);
}
