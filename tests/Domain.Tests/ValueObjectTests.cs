using Domain.Common;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

public class ValueObjectTests
{
    [Fact]
    public void Emails_with_same_value_are_equal_regardless_of_case_and_spaces()
    {
        Assert.Equal(Email.Create("  Juan@Example.com "), Email.Create("juan@example.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    public void Invalid_email_is_rejected(string input)
    {
        Assert.Throws<DomainException>(() => Email.Create(input));
    }
}

public class ValueObjectOperatorTests
{
    [Fact]
    public void Equality_operators_compare_values_not_references()
    {
        var a = Domain.Identity.ValueObjects.Email.Create("a@example.com");
        var b = Domain.Identity.ValueObjects.Email.Create("A@example.com");

        Assert.True(a == b);
        Assert.False(a != b);
        Assert.False(a == null);
    }
}
