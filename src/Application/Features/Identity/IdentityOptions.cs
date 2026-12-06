namespace Application.Features.Identity;

public sealed class IdentityOptions
{
    public const string SectionName = "Identity";

    // Secret a teacher must enter to sign up as a teacher. Empty = teacher sign-up disabled.
    public string? TeacherInviteCode { get; set; }
}
