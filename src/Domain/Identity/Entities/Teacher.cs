using Domain.Common;
using Domain.Identity.Events;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Entities;

public sealed class Teacher : AggregateRoot<TeacherId>
{
    public const int MaxNameLength = 100;

    public string Name { get; private set; } = default!;
    public Email Email { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public DateTime CreatedAtUtc { get; private set; }

    public Role Role => Role.Teacher;

    private Teacher() { }

    public static Teacher Register(string name, Email email, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Name is required.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException("Name is too long.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new DomainException("Password hash is required.");

        var teacher = new Teacher
        {
            Id = TeacherId.New(),
            Name = name.Trim(),
            Email = email,
            PasswordHash = passwordHash,
            CreatedAtUtc = DateTime.UtcNow
        };
        teacher.Raise(new TeacherRegistered(teacher.Id));
        return teacher;
    }

    public static Teacher FromPersistence(TeacherId id, string name, Email email,
        string passwordHash, DateTime createdAtUtc) => new()
    {
        Id = id,
        Name = name,
        Email = email,
        PasswordHash = passwordHash,
        CreatedAtUtc = createdAtUtc
    };
}
