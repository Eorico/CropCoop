using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.Events;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

public class LearnerTests
{
    private static readonly SectionId Section = SectionId.New();

    private static Learner NewLearner() =>
        Learner.Register("Juan", Section, Email.Create("juan@example.com"), "hash");

    [Fact]
    public void Register_starts_as_learner_with_zero_points_in_its_section_and_raises_event()
    {
        var learner = NewLearner();

        Assert.Equal(Role.Learner, learner.Role);
        Assert.Equal(0, learner.Points);
        Assert.Equal(Section, learner.SectionId);
        var evt = Assert.IsType<LearnerRegistered>(Assert.Single(learner.DomainEvents));
        Assert.Equal(Section, evt.SectionId);
    }

    [Fact]
    public void Register_requires_a_name()
    {
        Assert.Throws<DomainException>(() => Learner.Register(" ", Section, Email.Create("a@b.c"), "hash"));
    }

    [Fact]
    public void Register_requires_a_section()
    {
        Assert.Throws<DomainException>(() => Learner.Register("Juan", default, Email.Create("a@b.c"), "hash"));
    }

    [Fact]
    public void Register_rejects_overlong_names()
    {
        var name = new string('x', Learner.MaxNameLength + 1);
        Assert.Throws<DomainException>(() => Learner.Register(name, Section, Email.Create("a@b.c"), "hash"));
    }

    [Fact]
    public void Negative_points_are_rejected()
    {
        var learner = NewLearner();

        Assert.Throws<DomainException>(() => learner.AwardPoints(-1));
        Assert.Equal(0, learner.Points);
    }

    [Fact]
    public void FromPersistence_restores_every_field_without_raising_events()
    {
        var id = LearnerId.New();
        var created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        var learner = Learner.FromPersistence(id, "Ana", Section, Email.Create("ana@example.com"),
            "hash", Role.Learner, 120, created);

        Assert.Equal(id, learner.Id);
        Assert.Equal(Section, learner.SectionId);
        Assert.Equal(120, learner.Points);
        Assert.Equal(created, learner.CreatedAtUtc);
        Assert.Empty(learner.DomainEvents);
    }
}
