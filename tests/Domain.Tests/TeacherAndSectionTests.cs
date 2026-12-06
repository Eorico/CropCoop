using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.Events;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

public class TeacherAndSectionTests
{
    [Fact]
    public void Teacher_registers_with_teacher_role_and_event()
    {
        var teacher = Teacher.Register("Ana", Email.Create("ana@example.com"), "hash");

        Assert.Equal(Role.Teacher, teacher.Role);
        Assert.IsType<TeacherRegistered>(Assert.Single(teacher.DomainEvents));
    }

    [Fact]
    public void Section_belongs_to_its_teacher_only()
    {
        var owner = TeacherId.New();
        var section = Section.Create("BTVTED 4A", owner, JoinCode.New());

        Assert.True(section.IsOwnedBy(owner.Value));
        Assert.False(section.IsOwnedBy(Guid.NewGuid()));
        Assert.IsType<SectionCreated>(Assert.Single(section.DomainEvents));
    }

    [Fact]
    public void Section_requires_a_name_and_a_teacher()
    {
        Assert.Throws<DomainException>(() => Section.Create(" ", TeacherId.New(), JoinCode.New()));
        Assert.Throws<DomainException>(() => Section.Create("4A", default, JoinCode.New()));
    }

    [Fact]
    public void New_join_codes_are_valid_and_differ()
    {
        var codes = Enumerable.Range(0, 50).Select(_ => JoinCode.New().Value).ToList();

        Assert.All(codes, c => Assert.Equal(c, JoinCode.Create(c).Value));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void Join_code_is_case_insensitive()
    {
        var code = JoinCode.New();
        Assert.Equal(code, JoinCode.Create(code.Value.ToLowerInvariant()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("SHORT")]
    [InlineData("ABCDEFG0")]   // 0 is excluded (looks like O)
    [InlineData("ABCDEFGHJ")]  // too long
    public void Invalid_join_codes_are_rejected(string input)
    {
        Assert.False(JoinCode.TryCreate(input, out _));
    }
}
