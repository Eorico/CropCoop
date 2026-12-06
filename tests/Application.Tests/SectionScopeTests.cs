using Application.Features.Identity.Commands.CreateSection;
using Application.Features.Identity.Queries.GetMySections;
using Application.Features.Identity.Queries.GetSectionLearners;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Tests;

public class SectionScopeTests
{
    private readonly IdentityTestBed _bed = new();

    private static FakeCurrentUser TeacherUser(Teacher t) =>
        new() { IsAuthenticated = true, Role = "Teacher", UserId = t.Id.Value };

    [Fact]
    public async Task Teacher_creates_section_with_a_join_code()
    {
        var teacher = _bed.AddTeacher();

        var result = await new CreateSectionCommandHandler(_bed.Sections, TeacherUser(teacher))
            .Handle(new CreateSectionCommand("BTVTED 4A"), default);

        Assert.True(result.IsSuccess);
        Assert.True(JoinCode.TryCreate(result.Value.JoinCode, out _));
        Assert.True(Assert.Single(_bed.Sections.Items).IsOwnedBy(teacher.Id.Value));
    }

    [Fact]
    public async Task Teacher_lists_only_their_own_sections()
    {
        var ana = _bed.AddTeacher("ana@example.com");
        var ben = _bed.AddTeacher("ben@example.com");
        _bed.AddSection(ana.Id);
        _bed.AddSection(ben.Id);

        var sections = await new GetMySectionsQueryHandler(_bed.Sections, TeacherUser(ana))
            .Handle(new GetMySectionsQuery(), default);

        Assert.Single(sections);
    }

    [Fact]
    public async Task Teacher_reads_roster_of_own_section()
    {
        var ana = _bed.AddTeacher();
        var section = _bed.AddSection(ana.Id);
        _bed.Learners.Items.Add(Learner.Register("Juan", section.Id, Email.Create("juan@example.com"), "h"));

        var result = await new GetSectionLearnersQueryHandler(_bed.Sections, _bed.Learners, TeacherUser(ana))
            .Handle(new GetSectionLearnersQuery(section.Id.Value), default);

        Assert.Equal("Juan", Assert.Single(result.Value).Name);
    }

    [Fact]
    public async Task Another_teachers_section_reads_as_not_found()
    {
        var ana = _bed.AddTeacher("ana@example.com");
        var ben = _bed.AddTeacher("ben@example.com");
        var bensSection = _bed.AddSection(ben.Id);

        var result = await new GetSectionLearnersQueryHandler(_bed.Sections, _bed.Learners, TeacherUser(ana))
            .Handle(new GetSectionLearnersQuery(bensSection.Id.Value), default);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }
}
