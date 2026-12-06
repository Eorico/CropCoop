using Domain.Common;

namespace Application.Features.Identity.Common;

public static class IdentityErrors
{
    public static readonly Error EmailTaken =
        Error.Conflict("Identity.EmailTaken", "An account with this email already exists.");

    // One message for unknown email and wrong password, so attackers can't probe for accounts.
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Identity.InvalidCredentials", "Email or password is incorrect.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Identity.InvalidRefreshToken", "The refresh token is invalid or expired. Sign in again.");

    public static readonly Error InvalidJoinCode =
        Error.NotFound("Identity.InvalidJoinCode", "No section matches that join code.");

    public static readonly Error InvalidInviteCode =
        Error.Forbidden("Identity.InvalidInviteCode", "The teacher invite code is not valid.");

    public static readonly Error AccountNotFound =
        Error.NotFound("Identity.AccountNotFound", "The account no longer exists.");

    public static readonly Error SectionNotFound =
        Error.NotFound("Identity.SectionNotFound", "Section not found.");
}
