using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Missions.Entities;
using Domain.Missions.ValueObjects;
using Domain.Progression.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class MissionRepository : IMissionRepository
{
    private readonly IMongoCollection<MissionDocument> _collection;

    public MissionRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<MissionDocument>(Collections.Missions);

    public async Task<Mission?> GetByIdAsync(MissionId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<Mission>> ListBySectionAsync(SectionId sectionId, CancellationToken ct) =>
        (await _collection.Find(d => d.SectionId == sectionId.Value).SortByDescending(d => d.AssignedAtUtc).ToListAsync(ct))
            .Select(ToDomain).ToList();

    public Task AddAsync(Mission mission, CancellationToken ct) =>
        _collection.InsertOneAsync(ToDocument(mission, 1), cancellationToken: ct);

    public async Task UpdateAsync(Mission mission, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(d => d.Id == mission.Id.Value && d.Version == mission.Version,
            ToDocument(mission, mission.Version + 1), cancellationToken: ct);
        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The mission was changed by another request. Reload and try again.");
    }

    private static MissionDocument ToDocument(Mission m, long version) => new()
    {
        Id = m.Id.Value, SectionId = m.SectionId.Value, TeacherId = m.TeacherId.Value, Title = m.Title,
        Description = m.Description,
        Goals = m.Goals.Select(g => new GoalDocument { Kind = g.Kind.ToString(), Code = g.Code, Count = g.Count }).ToList(),
        RewardPoints = m.RewardPoints, AssignedAtUtc = m.AssignedAtUtc, DueAtUtc = m.DueAtUtc, ClosedAtUtc = m.ClosedAtUtc,
        Version = version
    };

    private static Mission ToDomain(MissionDocument d) => Mission.FromPersistence(
        new MissionId(d.Id), new SectionId(d.SectionId), new TeacherId(d.TeacherId), d.Title, d.Description,
        d.Goals.Select(g => new Goal(Enum.Parse<GoalKind>(g.Kind), g.Code, g.Count)), d.RewardPoints, d.AssignedAtUtc,
        d.DueAtUtc, d.ClosedAtUtc, d.Version);
}

public sealed class MissionCompletionRepository : IMissionCompletionRepository
{
    private readonly IMongoCollection<MissionCompletionDocument> _collection;

    public MissionCompletionRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<MissionCompletionDocument>(Collections.MissionCompletions);

    public async Task<MissionCompletion?> GetAsync(MissionId missionId, LearnerId learnerId, CancellationToken ct)
    {
        var key = MissionCompletionDocument.KeyFor(missionId.Value, learnerId.Value);
        var doc = await _collection.Find(d => d.Id == key).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<MissionCompletion>> ListByLearnerAsync(LearnerId learnerId, CancellationToken ct) =>
        (await _collection.Find(d => d.LearnerId == learnerId.Value).ToListAsync(ct)).Select(ToDomain).ToList();

    public async Task<IReadOnlyList<MissionCompletion>> ListByMissionAsync(MissionId missionId, CancellationToken ct) =>
        (await _collection.Find(d => d.MissionId == missionId.Value).ToListAsync(ct)).Select(ToDomain).ToList();

    public Task AddAsync(MissionCompletion c, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(() => _collection.InsertOneAsync(new MissionCompletionDocument
        {
            Id = MissionCompletionDocument.KeyFor(c.MissionId.Value, c.LearnerId.Value),
            MissionId = c.MissionId.Value, LearnerId = c.LearnerId.Value, CompletedAtUtc = c.CompletedAtUtc,
            PointsAwarded = c.PointsAwarded
        }, cancellationToken: ct), "This mission completion");

    private static MissionCompletion ToDomain(MissionCompletionDocument d) =>
        new(new MissionId(d.MissionId), new LearnerId(d.LearnerId), d.CompletedAtUtc, d.PointsAwarded);
}

public sealed class LearnerBadgeRepository : ILearnerBadgeRepository
{
    private readonly IMongoCollection<LearnerBadgeDocument> _collection;

    public LearnerBadgeRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<LearnerBadgeDocument>(Collections.LearnerBadges);

    public async Task<IReadOnlyList<LearnerBadge>> ListAsync(LearnerId learnerId, CancellationToken ct) =>
        (await _collection.Find(d => d.LearnerId == learnerId.Value).ToListAsync(ct)).Select(ToDomain).ToList();

    public async Task<LearnerBadge?> GetAsync(LearnerId learnerId, string badgeCode, CancellationToken ct)
    {
        var key = LearnerBadgeDocument.KeyFor(learnerId.Value, badgeCode);
        var doc = await _collection.Find(d => d.Id == key).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public Task AddAsync(LearnerBadge b, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(() => _collection.InsertOneAsync(new LearnerBadgeDocument
        {
            Id = LearnerBadgeDocument.KeyFor(b.LearnerId.Value, b.BadgeCode), LearnerId = b.LearnerId.Value,
            BadgeCode = b.BadgeCode, EarnedAtUtc = b.EarnedAtUtc
        }, cancellationToken: ct), "This badge");

    private static LearnerBadge ToDomain(LearnerBadgeDocument d) => new(new LearnerId(d.LearnerId), d.BadgeCode, d.EarnedAtUtc);
}
