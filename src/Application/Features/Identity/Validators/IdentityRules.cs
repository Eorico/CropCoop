using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using FluentValidation;

namespace Application.Features.Identity.Validators;

// Shared field rules, written once for every identity command.
internal static class IdentityRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
    public const int MaxEmailLength = 254;
    public const int MaxTokenLength = 200;

    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Learner.MaxNameLength);

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(MaxEmailLength).EmailAddress();

    public static IRuleBuilderOptions<T, string> ValidNewPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MinimumLength(MinPasswordLength).MaximumLength(MaxPasswordLength);

    public static IRuleBuilderOptions<T, string> ValidJoinCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Length(JoinCode.Length);
}
