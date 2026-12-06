using System.Reflection;
using Application.Behaviors.Authorization;
using Application.Behaviors.Caching;
using Application.Behaviors.Idempotency;
using Application.Behaviors.Logging;
using Application.Behaviors.Transaction;
using Application.Behaviors.Validation;
using Application.Features.Identity.Common;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            // Registration order is execution order (outermost first), per the plan's pipeline.
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(IdempotencyBehavior<,>));
            cfg.AddOpenBehavior(typeof(CachingBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly);

        // Identity helpers shared by the sign-in slices.
        services.AddScoped<AccountDirectory>();
        services.AddScoped<AuthTokenIssuer>();

        return services;
    }
}
