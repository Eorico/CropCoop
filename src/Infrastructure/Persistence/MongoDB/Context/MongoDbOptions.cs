namespace Infrastructure.Persistence.MongoDB.Context;

public sealed class MongoDbOptions
{
    public const string SectionName = "MongoDb";
    public string ConnectionString { get; set; } = default!;
    public string DatabaseName { get; set; } = default!;

    // Create/verify collection indexes when the app starts. Tests that don't use MongoDB turn this off.
    public bool CreateIndexesOnStartup { get; set; } = true;
}
