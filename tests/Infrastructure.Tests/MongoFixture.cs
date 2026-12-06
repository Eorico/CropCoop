using Infrastructure.Persistence.MongoDB.Configurations;
using Infrastructure.Persistence.MongoDB.Context;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Infrastructure.Tests;

// Integration tests run against a real MongoDB (default localhost:27017, or the
// CROPCOOP_TEST_MONGO environment variable) in a throwaway database that is dropped afterwards.
// When MongoDB isn't reachable these tests are skipped, not failed.
public sealed class MongoFixture : IAsyncLifetime
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("CROPCOOP_TEST_MONGO") ?? "mongodb://localhost:27017";

    public static readonly bool IsAvailable = Probe();

    public MongoDbContext Context { get; }
    private readonly string _databaseName = $"cropcoop_test_{Guid.NewGuid():N}";

    public MongoFixture() => Context = new MongoDbContext(Options.Create(Settings));

    private MongoDbOptions Settings => new() { ConnectionString = ConnectionString, DatabaseName = _databaseName };

    public async Task InitializeAsync()
    {
        if (!IsAvailable) return;
        await new MongoIndexInitializer(Context, Options.Create(Settings), NullLogger<MongoIndexInitializer>.Instance)
            .StartAsync(default);
    }

    public async Task DisposeAsync()
    {
        if (IsAvailable) await Context.Database.Client.DropDatabaseAsync(_databaseName);
    }

    private static bool Probe()
    {
        try
        {
            var settings = MongoClientSettings.FromConnectionString(ConnectionString);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(2);
            new MongoClient(settings).GetDatabase("admin").RunCommand<BsonDocument>(new BsonDocument("ping", 1));
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class MongoFactAttribute : FactAttribute
{
    public MongoFactAttribute()
    {
        if (!MongoFixture.IsAvailable)
            Skip = $"MongoDB not reachable at {MongoFixture.ConnectionString}";
    }
}
