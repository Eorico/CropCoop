using Application.Abstractions.Catalog;
using Application.Abstractions.Services;
using Infrastructure.Catalog;
using Infrastructure.Simulation;
using Application.Abstractions.Caching;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Infrastructure.Caching;
using Infrastructure.Persistence.MongoDB.Configurations;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Repositories;
using Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration config)
    {
        // Bad or missing config stops the app at startup with a message naming the key,
        // instead of failing later on the first request.
        services.AddOptions<MongoDbOptions>()
            .Bind(config.GetSection(MongoDbOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString), "MongoDb:ConnectionString is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.DatabaseName), "MongoDb:DatabaseName is required.")
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is required.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience is required.")
            .Validate(o => (o.SigningKey?.Length ?? 0) >= JwtOptions.MinimumSigningKeyLength,
                $"Jwt:SigningKey must be at least {JwtOptions.MinimumSigningKeyLength} characters.")
            .Validate(o => o.AccessTokenMinutes > 0, "Jwt:AccessTokenMinutes must be greater than 0.")
            .Validate(o => o.RefreshTokenDays > 0, "Jwt:RefreshTokenDays must be greater than 0.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        // Persistence
        services.AddSingleton<MongoDbContext>();
        services.AddHostedService<MongoIndexInitializer>();
        services.AddScoped<ILearnerRepository, LearnerRepository>();
        services.AddScoped<ITeacherRepository, TeacherRepository>();
        services.AddScoped<ISectionRepository, SectionRepository>();
        services.AddScoped<IFarmRepository, FarmRepository>();
        services.AddScoped<ICropRepository, CropRepository>();
        services.AddScoped<IAttemptSessionRepository, AttemptSessionRepository>();
        services.AddScoped<IPointsLedger, PointsLedger>();
        services.AddScoped<IInventoryRepository, InventoryRepository>();
        services.AddScoped<ILearnerRewardRepository, LearnerRewardRepository>();
        services.AddScoped<ICoopRepository, CoopRepository>();
        services.AddScoped<IChickenRepository, ChickenRepository>();
        services.AddScoped<IMissionRepository, MissionRepository>();
        services.AddScoped<IMissionCompletionRepository, MissionCompletionRepository>();
        services.AddScoped<ILearnerBadgeRepository, LearnerBadgeRepository>();
        services.AddScoped<ILearnerProgressRepository, LearnerProgressRepository>();

        // Game content and simulation inputs.
        services.AddSingleton<ICropCatalog, StaticCropCatalog>();
        services.AddSingleton<IActivityCatalog, StaticActivityCatalog>();
        services.AddSingleton<IItemCatalog, StaticItemCatalog>();
        services.AddSingleton<IProgressionCatalog, StaticProgressionCatalog>();
        services.AddSingleton<IBreedCatalog, StaticBreedCatalog>();
        services.AddSingleton<IBadgeCatalog, StaticBadgeCatalog>();
        services.AddSingleton<IWeatherService, DailyWeatherService>();

        // Security
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IRefreshTokenFactory, RefreshTokenFactory>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();

        // Caching
        services.AddHybridCache();                         // L1 in-memory; add Redis L2 later
        services.AddSingleton<ICacheService, HybridCacheService>();

        return services;
    }
}
