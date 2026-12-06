using Domain.Common;
using Domain.Identity.Events;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Entities;

// A class group owned by one teacher. Learners join it with its join code.
public sealed class Section : AggregateRoot<SectionId>
{
    public const int MaxNameLength = 50;

    public string Name { get; private set; } = default!;
    public TeacherId TeacherId { get; private set; }
    public JoinCode JoinCode { get; private set; } = default!;
    public DateTime CreatedAtUtc { get; private set; }

    private Section() { }

    public static Section Create(string name, TeacherId teacherId, JoinCode joinCode)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Section name is required.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException("Section name is too long.");
        if (teacherId.Value == Guid.Empty) throw new DomainException("Section must have a teacher.");

        var section = new Section
        {
            Id = SectionId.New(),
            Name = name.Trim(),
            TeacherId = teacherId,
            JoinCode = joinCode,
            CreatedAtUtc = DateTime.UtcNow
        };
        section.Raise(new SectionCreated(section.Id, teacherId));
        return section;
    }

    public static Section FromPersistence(SectionId id, string name, TeacherId teacherId,
        JoinCode joinCode, DateTime createdAtUtc) => new()
    {
        Id = id,
        Name = name,
        TeacherId = teacherId,
        JoinCode = joinCode,
        CreatedAtUtc = createdAtUtc
    };

    // Teacher scope: a teacher may only see sections they own.
    public bool IsOwnedBy(Guid teacherId) => TeacherId.Value == teacherId;
}
