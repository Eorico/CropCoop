using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Application.Abstractions.Security;
using Infrastructure.Security;

namespace API.Security;

// Reads the caller from the validated access token. Never from the request body.
public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;
    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? User => _accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
    public string? Role => User?.FindFirstValue(JwtTokenService.RoleClaim);
    public Guid? UserId => ParseGuid(JwtRegisteredClaimNames.Sub);
    public Guid? SectionId => ParseGuid(JwtTokenService.SectionIdClaim);

    private Guid? ParseGuid(string claim) =>
        Guid.TryParse(User?.FindFirstValue(claim), out var id) ? id : null;
}
