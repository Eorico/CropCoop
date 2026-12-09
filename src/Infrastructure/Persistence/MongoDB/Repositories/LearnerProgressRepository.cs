using Application.Abstractions.Persistence.Repositories;
using Application.Features.Reporting.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class LearnerProgressRepository : ILearnerProgressRepository
{
    private readonly IMongoCollection<LearnerProgressDocument> _collection;

    public LearnerProgressRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<LearnerProgressDocument>(Collections.LearnerProgress);

    public async Task<LearnerProgress?> GetAsync(LearnerId learnerId, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == learnerId.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<LearnerProgress>> ListBySectionAsync(SectionId sectionId, CancellationToken ct) =>
        (await _collection.Find(d => d.SectionId == sectionId.Value).ToListAsync(ct)).Select(ToDomain).ToList();

    // Upsert guarded by Generation: if a newer projection is stored, the filter misses and the upsert
    // tries to insert a second document with the same _id, which fails with a duplicate key: ignored.
    public async Task SaveAsync(LearnerProgress p, CancellationToken ct)
    {
        try
        {
            await _collection.ReplaceOneAsync(d => d.Id == p.LearnerId.Value && d.Generation <= p.Generation,
                ToDocument(p), new ReplaceOptions { IsUpsert = true }, ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // A newer projection is already stored.
        }
    }

    private static LearnerProgressDocument ToDocument(LearnerProgress p) => new()
    {
        Id = p.LearnerId.Value,
        SectionId = p.SectionId.Value,
        Name = p.Name,
        Generation = p.Generation,
        Activities = p.Activities.Select(a => new ActivityProgressDocument
        {
            Code = a.Code, Attempts = a.Attempts, BestScore = a.BestScore, LastScore = a.LastScore, MaxScore = a.MaxScore,
            CorrectAnswers = a.CorrectAnswers, IncorrectAnswers = a.IncorrectAnswers, BestMedal = a.BestMedal.ToString(),
            LastCompletedAtUtc = a.LastCompletedAtUtc
        }).ToList(),
        RecentAttempts = p.RecentAttempts.Select(s => new AttemptSummaryDocument
        {
            AttemptId = s.AttemptId, ActivityCode = s.ActivityCode, Mode = s.Mode.ToString(), Score = s.Score,
            MaxScore = s.MaxScore, Medal = s.Medal.ToString(), ElapsedSeconds = s.ElapsedSeconds, CompletedAtUtc = s.CompletedAtUtc,
            Answers = s.Answers.Select(a => new AnswerOutcomeDocument
            {
                DecisionPointId = a.DecisionPointId, IsCorrect = a.IsCorrect, PointsEarned = a.PointsEarned
            }).ToList()
        }).ToList(),
        Missions = p.Missions.Select(m => new CompletedMissionDocument
        {
            MissionId = m.MissionId, CompletedAtUtc = m.CompletedAtUtc, PointsAwarded = m.PointsAwarded
        }).ToList(),
        Badges = p.Badges.Select(b => new EarnedBadgeDocument { Code = b.Code, EarnedAtUtc = b.EarnedAtUtc }).ToList(),
        LastActiveAtUtc = p.LastActiveAtUtc,
        UpdatedAtUtc = p.UpdatedAtUtc
    };

    private static ChallengeMedal Medal(string s) => Enum.TryParse<ChallengeMedal>(s, out var m) ? m : ChallengeMedal.None;

    private static LearnerProgress ToDomain(LearnerProgressDocument d) => new(
        new LearnerId(d.Id), new SectionId(d.SectionId), d.Name, d.Generation,
        d.Activities.Select(a => new ActivityProgress(a.Code, a.Attempts, a.BestScore, a.LastScore, a.MaxScore,
            a.CorrectAnswers, a.IncorrectAnswers, Medal(a.BestMedal), a.LastCompletedAtUtc)).ToList(),
        d.RecentAttempts.Select(s => new AttemptSummary(s.AttemptId, s.ActivityCode,
            Enum.TryParse<AttemptMode>(s.Mode, out var mode) ? mode : AttemptMode.Practice, s.Score, s.MaxScore, Medal(s.Medal),
            s.ElapsedSeconds, s.Answers.Select(a => new AnswerOutcome(a.DecisionPointId, a.IsCorrect, a.PointsEarned)).ToList(),
            s.CompletedAtUtc)).ToList(),
        d.Missions.Select(m => new CompletedMission(m.MissionId, m.CompletedAtUtc, m.PointsAwarded)).ToList(),
        d.Badges.Select(b => new EarnedBadge(b.Code, b.EarnedAtUtc)).ToList(),
        d.LastActiveAtUtc, d.UpdatedAtUtc);
}
