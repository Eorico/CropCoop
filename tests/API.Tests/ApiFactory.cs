using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;

namespace API.Tests;

// Hosts the real API in memory with known test settings, so tests never depend on a local .env.
// MongoDB is swapped for in-memory stores; everything else (JWT, policies, pipeline) is real.
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "test-signing-key-that-is-at-least-32-chars";
    public const string InviteCode = "test-invite-code";

    private readonly Dictionary<string, string?> _overrides;

    public InMemoryLearnerRepository Learners { get; } = new();
    public InMemoryTeacherRepository Teachers { get; } = new();
    public InMemorySectionRepository Sections { get; } = new();
    public InMemoryRefreshTokenStore RefreshTokens { get; } = new();
    public InMemoryFarmRepository Farms { get; } = new();
    public InMemoryCropRepository Crops { get; } = new();
    public FixedWeather Weather { get; } = new();
    public InMemoryAttemptRepository Attempts { get; } = new();
    public InMemoryInventoryRepository Inventories { get; } = new();
    public InMemoryLearnerRewardRepository Rewards { get; } = new();
    public InMemoryCoopRepository Coops { get; } = new();
    public InMemoryChickenRepository Chickens { get; } = new();
    public InMemoryMissionRepository Missions { get; } = new();
    public InMemoryMissionCompletionRepository MissionCompletions { get; } = new();
    public InMemoryLearnerBadgeRepository Badges { get; } = new();
    public InMemoryLearnerProgressRepository Progress { get; } = new();
    public InMemoryPointsLedger Ledger { get; }

    public ApiFactory() : this(new Dictionary<string, string?>()) { }

    // Internal so xUnit sees a single public constructor when using this as a class fixture.
    internal ApiFactory(Dictionary<string, string?> overrides)
    {
        _overrides = overrides;
        Ledger = new InMemoryPointsLedger(Learners);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["MongoDb:ConnectionString"] = "mongodb://localhost:27017",
                ["MongoDb:DatabaseName"] = "cropcoop_tests",
                ["MongoDb:CreateIndexesOnStartup"] = "false",
                ["Jwt:Issuer"] = "CropCoop",
                ["Jwt:Audience"] = "CropCoop.Clients",
                ["Jwt:SigningKey"] = SigningKey,
                ["Identity:TeacherInviteCode"] = InviteCode,
                ["RateLimit:AuthPermitLimit"] = "1000",
                ["RateLimit:GlobalPermitLimit"] = "1000",
            };
            foreach (var (key, value) in _overrides) settings[key] = value;
            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILearnerRepository>(Learners);
            services.AddSingleton<ITeacherRepository>(Teachers);
            services.AddSingleton<ISectionRepository>(Sections);
            services.AddSingleton<IRefreshTokenStore>(RefreshTokens);
            services.AddSingleton<IFarmRepository>(Farms);
            services.AddSingleton<ICropRepository>(Crops);
            services.AddSingleton<IAttemptSessionRepository>(Attempts);
            services.AddSingleton<IInventoryRepository>(Inventories);
            services.AddSingleton<ILearnerRewardRepository>(Rewards);
            services.AddSingleton<ICoopRepository>(Coops);
            services.AddSingleton<IChickenRepository>(Chickens);
            services.AddSingleton<IMissionRepository>(Missions);
            services.AddSingleton<IMissionCompletionRepository>(MissionCompletions);
            services.AddSingleton<ILearnerBadgeRepository>(Badges);
            services.AddSingleton<ILearnerProgressRepository>(Progress);
            services.AddSingleton<IPointsLedger>(Ledger);
            services.AddSingleton<Application.Abstractions.Services.IWeatherService>(Weather);
        });
    }
}
