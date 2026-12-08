using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Configurations;

// Creates the indexes the identity model relies on. Safe to run on every start:
// MongoDB skips indexes that already exist.
public sealed class MongoIndexInitializer : IHostedService
{
    private readonly MongoDbContext _context;
    private readonly MongoDbOptions _options;
    private readonly ILogger<MongoIndexInitializer> _logger;

    public MongoIndexInitializer(MongoDbContext context, IOptions<MongoDbOptions> options,
        ILogger<MongoIndexInitializer> logger)
    {
        _context = context;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        if (!_options.CreateIndexesOnStartup) return;

        try
        {
            await CreateIndexesAsync(ct);
            _logger.LogInformation("MongoDB indexes verified");
        }
        catch (Exception ex)
        {
            // Don't take the API down; /health/ready reports MongoDB problems.
            _logger.LogError(ex, "Creating MongoDB indexes failed");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    private async Task CreateIndexesAsync(CancellationToken ct)
    {
        var db = _context.Database;
        var unique = new CreateIndexOptions { Unique = true };

        var learners = db.GetCollection<LearnerDocument>(Collections.Learners);
        await learners.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<LearnerDocument>(Builders<LearnerDocument>.IndexKeys.Ascending(d => d.Email), unique),
            new CreateIndexModel<LearnerDocument>(Builders<LearnerDocument>.IndexKeys.Ascending(d => d.SectionId))
        }, ct);

        var teachers = db.GetCollection<TeacherDocument>(Collections.Teachers);
        await teachers.Indexes.CreateOneAsync(
            new CreateIndexModel<TeacherDocument>(Builders<TeacherDocument>.IndexKeys.Ascending(d => d.Email), unique),
            cancellationToken: ct);

        var sections = db.GetCollection<SectionDocument>(Collections.Sections);
        await sections.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<SectionDocument>(Builders<SectionDocument>.IndexKeys.Ascending(d => d.JoinCode), unique),
            new CreateIndexModel<SectionDocument>(Builders<SectionDocument>.IndexKeys.Ascending(d => d.TeacherId))
        }, ct);

        // One farm per learner.
        var farms = db.GetCollection<FarmDocument>(Collections.Farms);
        await farms.Indexes.CreateOneAsync(
            new CreateIndexModel<FarmDocument>(Builders<FarmDocument>.IndexKeys.Ascending(d => d.OwnerId), unique),
            cancellationToken: ct);

        // At most one growing crop per plot; harvested crops stay as history.
        var crops = db.GetCollection<CropDocument>(Collections.Crops);
        await crops.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<CropDocument>(
                Builders<CropDocument>.IndexKeys.Ascending(d => d.PlotId),
                new CreateIndexOptions<CropDocument>
                {
                    Unique = true,
                    Name = "PlotId_active_unique",
                    PartialFilterExpression = Builders<CropDocument>.Filter.Eq(d => d.IsActive, true)
                }),
            new CreateIndexModel<CropDocument>(
                Builders<CropDocument>.IndexKeys.Ascending(d => d.OwnerId).Ascending(d => d.IsActive))
        }, ct);

        // At most one open attempt per learner per activity; finished ones stay as history.
        var attempts = db.GetCollection<AttemptSessionDocument>(Collections.Attempts);
        await attempts.Indexes.CreateOneAsync(new CreateIndexModel<AttemptSessionDocument>(
            Builders<AttemptSessionDocument>.IndexKeys.Ascending(d => d.LearnerId).Ascending(d => d.ActivityCode),
            new CreateIndexOptions<AttemptSessionDocument>
            {
                Unique = true,
                Name = "LearnerId_ActivityCode_open_unique",
                PartialFilterExpression = Builders<AttemptSessionDocument>.Filter.Eq(d => d.IsOpen, true)
            }), cancellationToken: ct);

        // The points ledger pays each source once (SourceKey unique) and lists a learner's history.
        var ledger = db.GetCollection<PointsLedgerEntryDocument>(Collections.PointsLedger);
        await ledger.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<PointsLedgerEntryDocument>(
                Builders<PointsLedgerEntryDocument>.IndexKeys.Ascending(d => d.SourceKey), unique),
            new CreateIndexModel<PointsLedgerEntryDocument>(
                Builders<PointsLedgerEntryDocument>.IndexKeys.Ascending(d => d.LearnerId).Descending(d => d.AtUtc))
        }, ct);

        // Refresh tokens are looked up by hash (the _id) and revoked by family.
        // MongoDB deletes each one a day after it expires.
        var tokens = db.GetCollection<RefreshTokenDocument>(Collections.RefreshTokens);
        await tokens.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<RefreshTokenDocument>(Builders<RefreshTokenDocument>.IndexKeys.Ascending(d => d.FamilyId)),
            new CreateIndexModel<RefreshTokenDocument>(Builders<RefreshTokenDocument>.IndexKeys.Ascending(d => d.ExpiresAtUtc),
                new CreateIndexOptions { ExpireAfter = TimeSpan.FromDays(1) })
        }, ct);
    }
}
