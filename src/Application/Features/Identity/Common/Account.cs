using Application.Abstractions.Security;
using Application.Features.Identity.DTOs;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace Application.Features.Identity.Common;

// A learner or teacher seen the same way for sign-in and tokens.
public sealed record Account(Guid Id, string Name, Email Email, string PasswordHash, Role Role, Guid? SectionId)
{
    public static Account From(Learner l) =>
        new(l.Id.Value, l.Name, l.Email, l.PasswordHash, l.Role, l.SectionId.Value);

    public static Account From(Teacher t) =>
        new(t.Id.Value, t.Name, t.Email, t.PasswordHash, t.Role, null);

    public AuthSubject ToSubject() => new(Id, Email.Value, Role, SectionId);
    public UserSummary ToSummary() => new(Id, Name, Email.Value, Role.ToString());
}
