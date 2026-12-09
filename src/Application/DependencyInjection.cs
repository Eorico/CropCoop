using System.Reflection;
using Application.Behaviors.Authorization;
using Application.Behaviors.Caching;
using Application.Behaviors.Idempotency;
using Application.Behaviors.Logging;
using Application.Behaviors.Transaction;
using Application.Behaviors.Validation;
using Application.Features.Crops.Common;
using Application.Features.Identity.Common;
using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Poultry.Common;
using Domain.Learning.Rules;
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

        // Crop slices: load a crop the caller owns, with its catalog entry.
        services.AddScoped<CropAccess>();

        // The single path for item changes (exactly-once, all-or-nothing).
        services.AddScoped<InventoryService>();

        // Levels from the ledger; gates content by level.
        services.AddScoped<ProgressionService>();
        services.AddScoped<Features.Progression.LearnerFactsService>();
        services.AddScoped<Features.Reporting.Common.ProgressProjector>();

        services.AddScoped<ChickenAccess>();
        services.AddScoped<CoopView>();

        // Decision evaluators, one per decision kind. A new kind = one more line here (OCP).
        services.AddSingleton<IDecisionEvaluator, SingleChoiceEvaluator>();
        services.AddSingleton<IDecisionEvaluator, MultipleChoiceEvaluator>();
        services.AddSingleton<IDecisionEvaluator, OrderedStepsEvaluator>();
        services.AddSingleton<IDecisionEvaluator, IdentificationEvaluator>();
        services.AddSingleton<DecisionScorer>();

        return services;
    }
}
