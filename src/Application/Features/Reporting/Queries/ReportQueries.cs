using Application.Abstractions.Caching;
using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.Common;
using Application.Features.Identity.Common;
using Application.Features.Missions.Common;
using Application.Features.Reporting.Common;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Reporting.Queries;

// A class report for one of the teacher's own sections. Ownership is checked on every call; only
// then is the report read from a short-lived cache, which is cleared whenever a learner's progress
// in the section changes.
public sealed record GetSectionReportQuery(Guid SectionId) : IRequest<Result<SectionReportResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}

public sealed class GetSectionReportQueryHandler : IRequestHandler<GetSectionReportQuery, Result<SectionReportResponse>>
{
    public static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    private readonly ISectionRepository _sections;
    private readonly ILearnerRepository _learners;
    private readonly ILearnerProgressRepository _progress;
    private readonly ProgressProjector _projector;
    private readonly IMissionRepository _missions;
    private readonly IMissionCompletionRepository _completions;
    private readonly IActivityCatalog _activities;
    private readonly IProgressionCatalog _levels;
    private readonly ICacheService _cache;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetSectionReportQueryHandler(ISectionRepository sections, ILearnerRepository learners,
        ILearnerProgressRepository progress, ProgressProjector projector, IMissionRepository missions,
        IMissionCompletionRepository completions, IActivityCatalog activities, IProgressionCatalog levels,
        ICacheService cache, ICurrentUser currentUser, TimeProvider time)
    {
        _sections = sections;
        _learners = learners;
        _progress = progress;
        _projector = projector;
        _missions = missions;
        _completions = completions;
        _activities = activities;
        _levels = levels;
        _cache = cache;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<SectionReportResponse>> Handle(GetSectionReportQuery query, CancellationToken ct)
    {
        var section = await _sections.GetByIdAsync(new SectionId(query.SectionId), ct);
        if (section is null || !section.IsOwnedBy(_currentUser.UserId!.Value)) return IdentityErrors.SectionNotFound;

        return await _cache.GetOrCreateAsync(ProgressProjector.SectionReportKey(section.Id.Value),
            innerCt => BuildAsync(section.Id, section.Name, innerCt), CacheTtl, ct);
    }

    private async Task<SectionReportResponse> BuildAsync(SectionId sectionId, string sectionName, CancellationToken ct)
    {
        var learners = await _learners.ListBySectionAsync(sectionId, ct);
        var projections = (await _progress.ListBySectionAsync(sectionId, ct)).ToDictionary(p => p.LearnerId);

        // A learner with no projection yet (e.g. joined before reporting existed) is projected now.
        foreach (var l in learners.Where(l => !projections.ContainsKey(l.Id)))
            if (await _projector.RefreshAsync(l.Id, ct) is { } built) projections[l.Id] = built;

        var rows = learners
            .Select(l => (Learner: l, Progress: projections.GetValueOrDefault(l.Id), Standing: _levels.Levels.StandingFor(l.Points)))
            .OrderByDescending(x => x.Learner.Points).ThenBy(x => x.Learner.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var learnerRows = new List<LearnerRowResponse>();
        for (var i = 0; i < rows.Count; i++)
        {
            var (l, p, s) = rows[i];
            var rank = i > 0 && rows[i - 1].Learner.Points == l.Points ? learnerRows[i - 1].Rank : i + 1;
            learnerRows.Add(new LearnerRowResponse(rank, l.Id.Value, l.Name, l.Points, s.Level.Number, s.Level.Title,
                p?.Activities.Count ?? 0, p?.AttemptsCompleted ?? 0, p?.AccuracyPercent, p?.Missions.Count ?? 0,
                p?.Badges.Count ?? 0, p?.LastActiveAtUtc));
        }

        var all = projections.Values.Where(p => p.SectionId == sectionId).ToList();
        var activities = _activities.All.Select(a =>
        {
            var done = all.Select(p => p.Activities.FirstOrDefault(x => x.Code == a.Code)).OfType<ActivityProgress>().ToList();
            int? avgBest = done.Count == 0 ? null
                : (int)Math.Round(done.Average(d => d.MaxScore == 0 ? 0 : 100.0 * d.BestScore / d.MaxScore));
            return new ActivityRollupResponse(a.Code, a.Title, done.Count, avgBest,
                done.Sum(d => d.CorrectAnswers), done.Sum(d => d.IncorrectAnswers));
        }).ToList();

        var now = _time.GetUtcNow().UtcDateTime;
        var missions = new List<MissionRollupResponse>();
        foreach (var m in await _missions.ListBySectionAsync(sectionId, ct))
            missions.Add(new MissionRollupResponse(m.Id.Value, m.Title, m.StatusAt(now), (await _completions.ListByMissionAsync(m.Id, ct)).Count));

        var correct = all.Sum(p => p.CorrectAnswers);
        var answered = correct + all.Sum(p => p.IncorrectAnswers);
        return new SectionReportResponse(sectionId.Value, sectionName, learners.Count,
            learners.Count == 0 ? 0 : Math.Round(learners.Average(l => l.Points), 1),
            answered == 0 ? null : (int)Math.Round(100.0 * correct / answered),
            learnerRows, activities, missions, now);
    }
}

// One learner's progress, for the teacher of their section (any other caller gets 404). It is rebuilt
// from the source records on every read, so it is exact and repairs the projection if it fell behind.
public sealed record GetLearnerProgressQuery(Guid LearnerId) : IRequest<Result<LearnerProgressResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}

public sealed class GetLearnerProgressQueryHandler : IRequestHandler<GetLearnerProgressQuery, Result<LearnerProgressResponse>>
{
    private static readonly Error NotFound =
        Error.NotFound("Reporting.LearnerNotFound", "That learner is not in one of your sections.");

    private readonly ILearnerRepository _learners;
    private readonly ISectionRepository _sections;
    private readonly ProgressProjector _projector;
    private readonly ProgressionService _progression;
    private readonly IMissionRepository _missions;
    private readonly IActivityCatalog _activities;
    private readonly IBadgeCatalog _badges;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetLearnerProgressQueryHandler(ILearnerRepository learners, ISectionRepository sections, ProgressProjector projector,
        ProgressionService progression, IMissionRepository missions, IActivityCatalog activities, IBadgeCatalog badges,
        ICurrentUser currentUser, TimeProvider time)
    {
        _learners = learners;
        _sections = sections;
        _projector = projector;
        _progression = progression;
        _missions = missions;
        _activities = activities;
        _badges = badges;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<LearnerProgressResponse>> Handle(GetLearnerProgressQuery query, CancellationToken ct)
    {
        var learner = await _learners.GetByIdAsync(new LearnerId(query.LearnerId), ct);
        if (learner is null) return NotFound;
        var section = await _sections.GetByIdAsync(learner.SectionId, ct);
        if (section is null || !section.IsOwnedBy(_currentUser.UserId!.Value)) return NotFound;

        var p = (await _projector.RefreshAsync(learner.Id, ct))!;
        var standing = await _progression.StandingAsync(learner.Id, ct);
        var now = _time.GetUtcNow().UtcDateTime;
        string Title(string code) => _activities.Find(code)?.Title ?? code;
        string Prompt(string code, string dp) => _activities.Find(code)?.FindDecision(dp)?.Prompt ?? dp;

        var done = p.Missions.ToDictionary(m => m.MissionId);
        var missions = (await _missions.ListBySectionAsync(learner.SectionId, ct))
            .Select(m => done.TryGetValue(m.Id.Value, out var c)
                ? new LearnerMissionResponse(m.Id.Value, m.Title, m.StatusAt(now), true, c.CompletedAtUtc, c.PointsAwarded)
                : new LearnerMissionResponse(m.Id.Value, m.Title, m.StatusAt(now), false, null, 0))
            .ToList();

        return new LearnerProgressResponse(learner.Id.Value, learner.Name, learner.SectionId.Value, standing.Points,
            standing.Level.Number, standing.Level.Title, p.AttemptsCompleted, p.AccuracyPercent,
            p.Activities.Select(a => new ActivityProgressResponse(a.Code, Title(a.Code), a.Attempts, a.BestScore, a.LastScore,
                a.MaxScore, a.CorrectAnswers, a.IncorrectAnswers, a.BestMedal.ToString(), a.LastCompletedAtUtc)).ToList(),
            p.RecentAttempts.Select(s => new AttemptSummaryResponse(s.AttemptId, s.ActivityCode, Title(s.ActivityCode),
                s.Mode.ToString(), s.Score, s.MaxScore, s.Medal.ToString(), s.ElapsedSeconds,
                s.Answers.Select(x => new AnswerOutcomeResponse(x.DecisionPointId, Prompt(s.ActivityCode, x.DecisionPointId),
                    x.IsCorrect, x.PointsEarned)).ToList(), s.CompletedAtUtc)).ToList(),
            missions,
            p.Badges.Select(b => new LearnerBadgeResponse(b.Code, _badges.Find(b.Code)?.Name ?? b.Code, b.EarnedAtUtc)).ToList(),
            p.LastActiveAtUtc);
    }
}
