using API.Security;
using Domain.Identity.ValueObjects;
using Microsoft.AspNetCore.Authorization;

namespace API.Extensions;

public static class AuthorizationExtensions
{
    // Deny by default: every endpoint needs a valid token unless marked [AllowAnonymous].
    // Resource ownership (own profile, own sections) is checked in the use cases.
    public static IServiceCollection AddApiAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.TeacherOnly, p => p.RequireRole(nameof(Role.Teacher)))
            .AddPolicy(Policies.LearnerOnly, p => p.RequireRole(nameof(Role.Learner)));
        return services;
    }
}
