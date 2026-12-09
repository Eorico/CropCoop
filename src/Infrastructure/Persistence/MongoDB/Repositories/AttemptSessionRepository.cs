using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class AttemptSessionRepository : IAttemptSessionRepository
{
    private readonly IMongoCollection<AttemptSessionDocument> _collection;

    public AttemptSessionRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<AttemptSessionDocument>(Collections.Attempts);

    public async Task<AttemptSession?> GetByIdAsync(AttemptId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<AttemptSession?> FindOpenAsync(LearnerId learnerId, string activityCode, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.LearnerId == learnerId.Value && d.ActivityCode == activityCode && d.IsOpen)
            .FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<AttemptSession>> ListCompletedAsync(LearnerId learnerId, CancellationToken ct) =>
        (await _collection.Find(d => d.LearnerId == learnerId.Value && !d.IsOpen).SortBy(d => d.CompletedAtUtc).ToListAsync(ct))
            .Select(ToDomain).ToList();

    public Task AddAsync(AttemptSession attempt, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(attempt, version: 1), cancellationToken: ct),
            "An open attempt at this activity");

    public async Task UpdateAsync(AttemptSession attempt, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(
            d => d.Id == attempt.Id.Value && d.Version == attempt.Version,
            ToDocument(attempt, attempt.Version + 1),
            cancellationToken: ct);

        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The attempt was changed by another request. Reload and try again.");
    }

    private static AttemptSessionDocument ToDocument(AttemptSession s, long version) => new()
    {
        Id = s.Id.Value,
        LearnerId = s.LearnerId.Value,
        ActivityCode = s.ActivityCode,
        ActivityVersion = s.ActivityVersion,
        StartedAtUtc = s.StartedAtUtc,
        CompletedAtUtc = s.CompletedAtUtc,
        MaxScore = s.MaxScore,
        Score = s.Score,
        IsOpen = !s.IsCompleted,
        Mode = s.Mode.ToString(),
        Responses = s.Responses.Select(r => new DecisionResponseDocument
        {
            DecisionPointId = r.DecisionPointId, OptionIds = r.OptionIds.ToList(), IsCorrect = r.IsCorrect,
            Credit = r.Credit, PointsEarned = r.PointsEarned, Feedback = r.Feedback,
            ElapsedMs = (long)r.Elapsed.TotalMilliseconds, AnsweredAtUtc = r.AnsweredAtUtc
        }).ToList(),
        Version = version
    };

    private static AttemptSession ToDomain(AttemptSessionDocument d) => AttemptSession.FromPersistence(
        new AttemptId(d.Id), new LearnerId(d.LearnerId), d.ActivityCode, d.ActivityVersion, d.StartedAtUtc,
        d.CompletedAtUtc, d.MaxScore,
        d.Responses.Select(r => new DecisionResponse(r.DecisionPointId, r.OptionIds, r.IsCorrect, r.Credit,
            r.PointsEarned, r.Feedback, TimeSpan.FromMilliseconds(r.ElapsedMs), r.AnsweredAtUtc)),
        d.Version, Enum.TryParse<AttemptMode>(d.Mode, out var mode) ? mode : AttemptMode.Practice);
}
