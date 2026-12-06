namespace Application.Features.Identity.DTOs;

public sealed record UserSummary(Guid Id, string Name, string Email, string Role);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserSummary User);
