using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.ValueObjects;

namespace Application.Features.Identity.Common;

// Looks across learners and teachers. Emails are unique across both.
public sealed class AccountDirectory
{
    private readonly ILearnerRepository _learners;
    private readonly ITeacherRepository _teachers;

    public AccountDirectory(ILearnerRepository learners, ITeacherRepository teachers)
    {
        _learners = learners;
        _teachers = teachers;
    }

    public async Task<bool> EmailInUseAsync(Email email, CancellationToken ct) =>
        await _learners.ExistsByEmailAsync(email.Value, ct) || await _teachers.ExistsByEmailAsync(email.Value, ct);

    public async Task<Account?> FindByEmailAsync(Email email, CancellationToken ct)
    {
        var learner = await _learners.GetByEmailAsync(email.Value, ct);
        if (learner is not null) return Account.From(learner);

        var teacher = await _teachers.GetByEmailAsync(email.Value, ct);
        return teacher is null ? null : Account.From(teacher);
    }

    public async Task<Account?> FindByIdAsync(Guid id, Role role, CancellationToken ct) => role switch
    {
        Role.Learner => await _learners.GetByIdAsync(new LearnerId(id), ct) is { } l ? Account.From(l) : null,
        Role.Teacher => await _teachers.GetByIdAsync(new TeacherId(id), ct) is { } t ? Account.From(t) : null,
        _ => null
    };
}
