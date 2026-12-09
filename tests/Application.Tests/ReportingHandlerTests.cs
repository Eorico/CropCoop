using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Features.Gamification.Commands.ClaimBadge;
using Application.Features.Gamification.Common;
using Application.Features.Learning.Commands.StartAttempt;
using Application.Features.Learning.Commands.SubmitDecision;
using Application.Features.Missions.Commands;
using Application.Features.Missions.DTOs;
using Application.Features.Progression;
using Application.Features.Reporting.Common;
using Application.Features.Reporting.Queries;
using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Domain.Progression.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using TestSupport;

namespace Application.Tests;

public class ReportingHandlerTests
{
    // Two activities: "water" (two 5-point questions), "soil" (one).
    private sealed class Catalog : IActivityCatalog
    {
        private static DecisionPoint Q(string id) => new(id, $"Prompt {id}", DecisionKind.SingleChoice,
            new DecisionOption[] { new("a", "A"), new("b", "B") }, new[] { "a" }, 5, "Right.", "No.");

        public IReadOnlyList<Activity> All { get; } = new[]
        {
            new Activity("water", 1, "Watering", "C", "D", new[] { Q("q1"), Q("q2") }, completionBonus: 0),
            new Activity("soil", 1, "Soil", "C", "D", new[] { Q("q1") }, completionBonus: 0),
        };
        public Activity? Find(string code) => All.FirstOrDefault(a => a.Code == code);
    }

    private sealed class Badges : IBadgeCatalog
    {
        public IReadOnlyList<BadgeDefinition> All { get; } = new[]
        {
            new BadgeDefinition("first", "First", "One activity.", new[] { Goal.Activity(null) }, 5),
        };
        public BadgeDefinition? Find(string code) => All.FirstOrDefault(b => b.Code == code);
    }

    // A progress store that is down: projection writes fail.
    private sealed class BrokenProgressStore : ILearnerProgressRepository
    {
        public Task<LearnerProgress?> GetAsync(LearnerId id, CancellationToken ct) => throw new TimeoutException();
        public Task<IReadOnlyList<LearnerProgress>> ListBySectionAsync(SectionId id, CancellationToken ct) => throw new TimeoutException();
        public Task SaveAsync(LearnerProgress p, CancellationToken ct) => throw new TimeoutException("store down");
    }

    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemorySectionRepository _sections = new();
    private readonly InMemoryAttemptRepository _attempts = new();
    private readonly InMemoryMissionRepository _missions = new();
    private readonly InMemoryMissionCompletionRepository _completions = new();
    private readonly InMemoryLearnerBadgeRepository _owned = new();
    private readonly InMemoryLearnerProgressRepository _progress = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly DictionaryCache _cache = new();
    private readonly Catalog _catalog = new();
    private readonly ManualClock _clock = new();
    private readonly TeacherId _teacher = TeacherId.New();
    private readonly Section _section;
    private readonly LearnerId _ana;
    private readonly LearnerId _ben;

    public ReportingHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        _section = Section.Create("Grade 7", _teacher, JoinCode.New());
        _sections.Items.Add(_section);
        _ana = NewLearner("Ana", _section.Id);
        _ben = NewLearner("Ben", _section.Id);
    }

    private LearnerId NewLearner(string name, SectionId section)
    {
        var l = Learner.Register(name, section, Email.Create($"{Guid.NewGuid():N}@example.com"), "h");
        _learners.Items.Add(l);
        return l.Id;
    }

    private FakeCurrentUser AsLearner(LearnerId id) => new() { IsAuthenticated = true, Role = "Learner", UserId = id.Value };
    private FakeCurrentUser AsTeacher(TeacherId? id = null) => new() { IsAuthenticated = true, Role = "Teacher", UserId = (id ?? _teacher).Value };

    private ProgressionService Progression => new(_ledger, new TestProgressionCatalog());
    private ProgressProjector Projector(ILearnerProgressRepository? store = null) => new(_learners, _attempts, _completions, _owned,
        store ?? _progress, _catalog, _cache, _clock, NullLogger<ProgressProjector>.Instance);
    private LearnerFactsService Facts => new(_attempts, new InMemoryCropRepository(), new InMemoryChickenRepository(), _completions, _catalog, Progression);

    // Plays an activity to the end; `right` says which questions are answered correctly.
    private async Task Play(LearnerId who, string code, params bool[] right)
    {
        var attempt = (await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(who), _clock)
            .Handle(new StartAttemptCommand(code), default)).Value;
        var submit = new SubmitDecisionCommandHandler(_attempts, _catalog, _ledger, DecisionScorer.Default, AsLearner(who), _clock, Projector());
        for (var i = 0; i < attempt.Activity.DecisionPoints.Count; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(10));
            await submit.Handle(new SubmitDecisionCommand(attempt.Id, attempt.Activity.DecisionPoints[i].Id,
                new[] { right.ElementAtOrDefault(i) ? "a" : "b" }), default);
        }
    }

    private Task<Result<SectionReportResponse>> Report(TeacherId? who = null, SectionId? section = null) =>
        new GetSectionReportQueryHandler(_sections, _learners, _progress, Projector(), _missions, _completions, _catalog,
            new TestProgressionCatalog(), _cache, AsTeacher(who), _clock).Handle(new GetSectionReportQuery((section ?? _section.Id).Value), default);

    private Task<Result<LearnerProgressResponse>> Detail(LearnerId learner, TeacherId? who = null) =>
        new GetLearnerProgressQueryHandler(_learners, _sections, Projector(), Progression, _missions, _catalog, new Badges(),
            AsTeacher(who), _clock).Handle(new GetLearnerProgressQuery(learner.Value), default);

    [Fact]
    public async Task Finishing_an_attempt_projects_scores_and_right_and_wrong_answers()
    {
        await Play(_ana, "water", true, false);
        var afterOne = await _progress.GetAsync(_ana, default);
        await Play(_ana, "water", true, true);
        await Play(_ana, "soil", true);

        var p = (await _progress.GetAsync(_ana, default))!;
        var water = p.Activities.Single(a => a.Code == "water");

        Assert.Equal(1, afterOne!.Generation);
        Assert.Equal((2, 10, 10, 10), (water.Attempts, water.BestScore, water.LastScore, water.MaxScore));
        Assert.Equal((3, 1), (water.CorrectAnswers, water.IncorrectAnswers));
        Assert.Equal((3, 4, 1, 80), (p.AttemptsCompleted, p.CorrectAnswers, p.IncorrectAnswers, p.AccuracyPercent));
        Assert.Equal("soil", p.RecentAttempts.First().ActivityCode);                 // newest first
        Assert.False(p.RecentAttempts.Last().Answers[1].IsCorrect);
        Assert.Null(await _progress.GetAsync(_ben, default));                       // Ben hasn't finished anything
    }

    [Fact]
    public async Task Missions_and_badges_update_the_projection()
    {
        var mission = (await new AssignMissionCommandHandler(_sections, _learners, _missions, _catalog, AsTeacher(), _clock)
            .Handle(new AssignMissionCommand(_section.Id.Value, "Soil", null, new[] { new GoalRequest("CompleteActivity", "soil", 1) }, 8, null), default)).Value;
        await Play(_ana, "soil", true);
        await new CompleteMissionCommandHandler(_learners, _missions, _completions, Facts, _ledger, _catalog, AsLearner(_ana), _clock, Projector())
            .Handle(new CompleteMissionCommand(mission.Id), default);
        await new ClaimBadgeCommandHandler(new Badges(), _owned, Facts, _ledger, _catalog, AsLearner(_ana), _clock, Projector())
            .Handle(new ClaimBadgeCommand("first"), default);

        var p = (await _progress.GetAsync(_ana, default))!;
        Assert.Equal((3, mission.Id, 8, "first"), (p.Generation, p.Missions.Single().MissionId, p.Missions.Single().PointsAwarded, p.Badges.Single().Code));
    }

    [Fact]
    public async Task An_older_projection_never_replaces_a_newer_one()
    {
        await Play(_ana, "soil", true);
        var newer = (await _progress.GetAsync(_ana, default))!;
        await _progress.SaveAsync(newer with { Generation = 0, Activities = Array.Empty<ActivityProgress>() }, default);

        Assert.Single((await _progress.GetAsync(_ana, default))!.Activities);
    }

    [Fact]
    public async Task A_projection_failure_does_not_fail_the_learners_answer()
    {
        var attempt = (await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(_ana), _clock)
            .Handle(new StartAttemptCommand("soil"), default)).Value;
        var result = await new SubmitDecisionCommandHandler(_attempts, _catalog, _ledger, DecisionScorer.Default, AsLearner(_ana),
            _clock, Projector(new BrokenProgressStore())).Handle(new SubmitDecisionCommand(attempt.Id, "q1", new[] { "a" }), default);
        var detail = await Detail(_ana);   // the teacher's view rebuilds the missing projection

        Assert.True(result.Value.AttemptCompleted);
        Assert.Equal(1, detail.Value.AttemptsCompleted);
        Assert.NotNull(await _progress.GetAsync(_ana, default));
    }

    [Fact]
    public async Task Teachers_see_only_their_own_sections_and_learners()
    {
        var stranger = TeacherId.New();
        var otherSection = Section.Create("Other", stranger, JoinCode.New());
        _sections.Items.Add(otherSection);
        var outsider = NewLearner("Cid", otherSection.Id);

        Assert.Equal("Identity.SectionNotFound", (await Report(stranger)).Error.Code);
        Assert.Equal("Identity.SectionNotFound", (await Report(section: SectionId.New())).Error.Code);
        Assert.Equal("Reporting.LearnerNotFound", (await Detail(_ana, stranger)).Error.Code);
        Assert.Equal("Reporting.LearnerNotFound", (await Detail(outsider)).Error.Code);
        Assert.Equal("Reporting.LearnerNotFound", (await Detail(LearnerId.New())).Error.Code);
        Assert.True((await Report()).IsSuccess);
        Assert.True((await Report(stranger, otherSection.Id)).IsSuccess);
    }

    [Fact]
    public async Task The_class_report_ranks_learners_and_rolls_up_activities()
    {
        var cid = NewLearner("Cid", _section.Id);
        await Play(_ana, "water", true, false);     // 5 points
        await Play(_ben, "water", true, true);      // 10 points
        await Play(cid, "soil", true);              // 5 points

        var r = (await Report()).Value;
        var water = r.Activities.Single(a => a.Code == "water");

        Assert.Equal(new[] { ("Ben", 1), ("Ana", 2), ("Cid", 2) }, r.Learners.Select(l => (l.Name, l.Rank)));   // ties share a rank
        Assert.Equal((3, 6.7, 80), (r.LearnerCount, r.AveragePoints, r.AverageAccuracyPercent));
        Assert.Equal((2, 75, 3, 1), (water.LearnersCompleted, water.AverageBestPercent, water.CorrectAnswers, water.IncorrectAnswers));
        Assert.Equal(1, r.Activities.Single(a => a.Code == "soil").LearnersCompleted);
        Assert.Equal(50, r.Learners.Single(l => l.Name == "Ana").AccuracyPercent);
    }

    [Fact]
    public async Task The_report_is_cached_and_cleared_when_progress_changes()
    {
        await Play(_ana, "soil", true);
        var first = (await Report()).Value;

        // A change that bypasses the projector (here: a mission added directly) stays hidden by the cache...
        await _missions.AddAsync(Domain.Missions.Entities.Mission.Assign(_section.Id, _teacher, "Hidden", null,
            new[] { Goal.Eggs(1) }, 0, null, _clock.GetUtcNow().UtcDateTime), default);
        var cached = (await Report()).Value;

        // ...but a learner finishing an attempt clears the section's report.
        await Play(_ben, "soil", true);
        var fresh = (await Report()).Value;

        Assert.Same(first, cached);
        Assert.Empty(cached.Missions);
        Assert.Equal(1, fresh.Missions.Count);
        Assert.Equal(1, fresh.Learners.Single(l => l.Name == "Ben").AttemptsCompleted);
    }

    [Fact]
    public async Task Learners_without_a_projection_are_projected_when_the_report_is_built()
    {
        // An attempt finished without the projector (e.g. before reporting existed).
        var attempt = (await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(_ben), _clock)
            .Handle(new StartAttemptCommand("soil"), default)).Value;
        await new SubmitDecisionCommandHandler(_attempts, _catalog, _ledger, DecisionScorer.Default, AsLearner(_ben), _clock)
            .Handle(new SubmitDecisionCommand(attempt.Id, "q1", new[] { "a" }), default);

        var r = (await Report()).Value;

        Assert.Equal(1, r.Learners.Single(l => l.Name == "Ben").AttemptsCompleted);
        Assert.NotNull(await _progress.GetAsync(_ben, default));
    }

    [Fact]
    public async Task The_learner_view_shows_prompts_missions_badges_and_ledger_points()
    {
        await _missions.AddAsync(Domain.Missions.Entities.Mission.Assign(_section.Id, _teacher, "Soil", null,
            new[] { Goal.Activity("soil") }, 5, null, _clock.GetUtcNow().UtcDateTime), default);
        await Play(_ana, "water", false, true);

        var d = (await Detail(_ana)).Value;
        var attempt = d.RecentAttempts.Single();

        Assert.Equal(("Ana", 5, 1), (d.Name, d.Points, d.Level));
        Assert.Equal(("Watering", "Practice"), (attempt.Title, attempt.Mode));
        Assert.Equal(("Prompt q1", false), (attempt.Answers[0].Prompt, attempt.Answers[0].IsCorrect));
        Assert.Equal(("Soil", false), (d.Missions.Single().Title, d.Missions.Single().Completed));
        Assert.Empty(d.Badges);
    }
}
