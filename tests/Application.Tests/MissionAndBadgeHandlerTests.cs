using Application.Abstractions.Catalog;
using Application.Features.Gamification.Commands.ClaimBadge;
using Application.Features.Gamification.Common;
using Application.Features.Gamification.Queries.GetBadges;
using Application.Features.Learning.Commands.StartAttempt;
using Application.Features.Learning.Commands.SubmitDecision;
using Application.Features.Learning.DTOs;
using Application.Features.Missions.Commands;
using Application.Features.Missions.DTOs;
using Application.Features.Missions.Queries;
using Application.Features.Progression;
using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Domain.Progression.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class MissionAndBadgeHandlerTests
{
    // Two one-question activities (5 points each). Challenge times: gold 20 s, silver 40 s, bronze 60 s.
    private sealed class Catalog : IActivityCatalog
    {
        private static Activity One(string code) => new(code, 1, code, "C", "D", new[]
        {
            new DecisionPoint("q1", "?", DecisionKind.SingleChoice, new DecisionOption[] { new("a", "A"), new("b", "B") },
                new[] { "a" }, 5, "Right.", "No."),
        }, completionBonus: 0);

        public IReadOnlyList<Activity> All { get; } = new[] { One("crop-water"), One("crop-soil") };
        public Activity? Find(string code) => All.FirstOrDefault(a => a.Code == code);
    }

    private sealed class Badges : IBadgeCatalog
    {
        public IReadOnlyList<BadgeDefinition> All { get; } = new[]
        {
            new BadgeDefinition("first", "First", "One activity.", new[] { Goal.Activity(null) }, 5),
            new BadgeDefinition("gold", "Gold", "A gold medal.", new[] { new Goal(GoalKind.EarnChallengeMedal, "Gold", 1) }, 7),
            new BadgeDefinition("missioner", "Missioner", "One mission.", new[] { new Goal(GoalKind.CompleteMissions, null, 1) }, 4),
        };
        public BadgeDefinition? Find(string code) => All.FirstOrDefault(b => b.Code == code);
    }

    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemorySectionRepository _sections = new();
    private readonly InMemoryAttemptRepository _attempts = new();
    private readonly InMemoryCropRepository _crops = new();
    private readonly InMemoryChickenRepository _chickens = new();
    private readonly InMemoryMissionRepository _missions = new();
    private readonly InMemoryMissionCompletionRepository _completions = new();
    private readonly InMemoryLearnerBadgeRepository _owned = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly Catalog _catalog = new();
    private readonly ManualClock _clock = new();
    private readonly TeacherId _teacher = TeacherId.New();
    private readonly Section _section;
    private readonly LearnerId _learner;

    public MissionAndBadgeHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        _section = Section.Create("Grade 7", _teacher, JoinCode.New());
        _sections.Items.Add(_section);
        _learner = NewLearner(_section.Id);
    }

    private LearnerId NewLearner(SectionId section)
    {
        var l = Learner.Register("Ana", section, Email.Create($"{Guid.NewGuid():N}@example.com"), "h");
        _learners.Items.Add(l);
        return l.Id;
    }

    private FakeCurrentUser AsLearner(LearnerId? id = null) =>
        new() { IsAuthenticated = true, Role = "Learner", UserId = (id ?? _learner).Value };
    private FakeCurrentUser AsTeacher(TeacherId? id = null) =>
        new() { IsAuthenticated = true, Role = "Teacher", UserId = (id ?? _teacher).Value };

    private ProgressionService Progression => new(_ledger, new TestProgressionCatalog());
    private LearnerFactsService Facts => new(_attempts, _crops, _chickens, _completions, _catalog, Progression);
    private void Seconds(double s) => _clock.Advance(TimeSpan.FromSeconds(s));

    // Starts an attempt, waits, and answers (right or wrong).
    private async Task<DecisionResultResponse> Play(string code, bool challenge = false, double seconds = 5, bool right = true,
        LearnerId? who = null)
    {
        var attempt = (await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(who), _clock)
            .Handle(new StartAttemptCommand(code, challenge), default)).Value;
        Seconds(seconds);
        return (await new SubmitDecisionCommandHandler(_attempts, _catalog, _ledger, DecisionScorer.Default, AsLearner(who), _clock)
            .Handle(new SubmitDecisionCommand(attempt.Id, "q1", new[] { right ? "a" : "b" }), default)).Value;
    }

    private Task<Result<TeacherMissionResponse>> Assign(IReadOnlyList<GoalRequest> goals, int points = 10, TeacherId? who = null,
        SectionId? section = null) =>
        new AssignMissionCommandHandler(_sections, _learners, _missions, _catalog, AsTeacher(who), _clock)
            .Handle(new AssignMissionCommand((section ?? _section.Id).Value, "Water wise", null, goals, points, null), default);

    private Task<Result<CompleteMissionResponse>> Complete(Guid missionId, LearnerId? who = null) =>
        new CompleteMissionCommandHandler(_learners, _missions, _completions, Facts, _ledger, _catalog, AsLearner(who), _clock)
            .Handle(new CompleteMissionCommand(missionId), default);

    private Task<Result<ClaimBadgeResponse>> Claim(string code) =>
        new ClaimBadgeCommandHandler(new Badges(), _owned, Facts, _ledger, _catalog, AsLearner(), _clock)
            .Handle(new ClaimBadgeCommand(code), default);

    // ---- Timed challenges ----

    [Theory]
    [InlineData(20, true, "Gold", 10)]      // bronze 3 + silver 3 + gold 4
    [InlineData(35, true, "Silver", 6)]
    [InlineData(60, true, "Bronze", 3)]
    [InlineData(61, true, "None", 0)]       // too slow
    [InlineData(2, false, "None", 0)]       // fast but wrong
    public async Task Challenges_are_timed_by_the_server_and_scored(double seconds, bool right, string medal, int bonus)
    {
        var result = await Play("crop-water", challenge: true, seconds: seconds, right: right);

        Assert.Equal((medal, bonus), (result.Challenge!.Medal, result.Challenge.BonusAwarded));
        Assert.Equal(seconds, result.Challenge.ElapsedSeconds);
        Assert.Equal((right ? 5 : 0) + bonus, _ledger.TotalFor(_learner));
    }

    [Fact]
    public async Task Medal_tiers_pay_once_and_a_better_medal_pays_only_the_difference()
    {
        var bronze = await Play("crop-water", challenge: true, seconds: 50);
        var gold = await Play("crop-water", challenge: true, seconds: 10);
        var goldAgain = await Play("crop-water", challenge: true, seconds: 10);
        var practice = await Play("crop-water");

        Assert.Equal((3, 7, 0), (bonus: bronze.Challenge!.BonusAwarded, gold.Challenge!.BonusAwarded, goldAgain.Challenge!.BonusAwarded));
        Assert.Null(practice.Challenge);
        Assert.Equal(5 + 10, _ledger.TotalFor(_learner));   // decision points are paid once per learner too
    }

    [Fact]
    public async Task An_open_attempt_of_the_other_mode_must_be_finished_first()
    {
        var practice = await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(), _clock)
            .Handle(new StartAttemptCommand("crop-water"), default);
        var challenge = await new StartAttemptCommandHandler(_attempts, _catalog, Progression, AsLearner(), _clock)
            .Handle(new StartAttemptCommand("crop-water", Challenge: true), default);

        Assert.True(practice.IsSuccess);
        Assert.Equal("Learning.AttemptInProgress", challenge.Error.Code);
    }

    // ---- Missions ----

    [Fact]
    public async Task Teachers_assign_missions_only_to_their_own_sections_with_real_goals()
    {
        var other = await Assign(new[] { new GoalRequest("CompleteActivity", "crop-water", 1) }, who: TeacherId.New());
        var typo = await Assign(new[] { new GoalRequest("CompleteActivity", "crop-wter", 1) });
        var kind = await Assign(new[] { new GoalRequest("Dance", null, 1) });
        var level = await Assign(new[] { new GoalRequest("ReachLevel", null, 3) });
        var ok = await Assign(new[] { new GoalRequest("completeactivitygroup", "crop-", 1) });

        Assert.Equal("Identity.SectionNotFound", other.Error.Code);
        Assert.All(new[] { typo, kind, level }, r => Assert.Equal("Mission.InvalidGoal", r.Error.Code));
        Assert.Equal(("Open", 1), (ok.Value.Status, ok.Value.LearnerCount));
        Assert.Equal(1, _missions.Count);
    }

    [Fact]
    public async Task Only_work_after_assignment_counts_and_a_mission_completes_once()
    {
        await Play("crop-water");                    // before the mission: doesn't count
        Seconds(60);
        var mission = (await Assign(new[] { new GoalRequest("CompleteActivity", "crop-water", 1) }, points: 12)).Value;

        var early = await Complete(mission.Id);
        await Play("crop-water");
        var done = await Complete(mission.Id);
        var again = await Complete(mission.Id);
        var list = (await new GetSectionMissionsQueryHandler(_sections, _learners, _missions, _completions, _catalog, AsTeacher(), _clock)
            .Handle(new GetSectionMissionsQuery(_section.Id.Value), default)).Value;

        Assert.Equal("Mission.NotComplete", early.Error.Code);
        Assert.Equal((12, false, true), (done.Value.PointsAwarded, done.Value.IsReplay, done.Value.Mission.Completed));
        Assert.Equal((12, true), (again.Value.PointsAwarded, again.Value.IsReplay));   // the same result again, not paid again
        Assert.Equal(5 + 12, _ledger.TotalFor(_learner));
        Assert.Equal(1, Assert.Single(list).CompletedCount);
    }

    [Fact]
    public async Task Parallel_completions_pay_once()
    {
        var mission = (await Assign(new[] { new GoalRequest("CompleteActivity", null, 1) })).Value;
        await Play("crop-soil");

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Complete(mission.Id))));

        Assert.All(results, r => Assert.True(r.IsSuccess));
        Assert.Single(results, r => !r.Value.IsReplay);
        Assert.Equal(5 + 10, _ledger.TotalFor(_learner));
        Assert.Equal(1, _completions.Count);
    }

    [Fact]
    public async Task Missions_belong_to_one_section_and_stop_when_closed()
    {
        var mission = (await Assign(new[] { new GoalRequest("CompleteActivity", null, 1) })).Value;
        var outsider = NewLearner(SectionId.New());
        await Play("crop-soil");
        await Play("crop-soil", who: outsider);

        var foreign = await Complete(mission.Id, outsider);
        var otherTeacherClose = await new CloseMissionCommandHandler(_missions, _completions, _learners, _catalog,
            AsTeacher(TeacherId.New()), _clock).Handle(new CloseMissionCommand(mission.Id), default);
        await new CloseMissionCommandHandler(_missions, _completions, _learners, _catalog, AsTeacher(), _clock)
            .Handle(new CloseMissionCommand(mission.Id), default);
        var closed = await Complete(mission.Id);
        var mine = (await new GetMyMissionsQueryHandler(_learners, _missions, _completions, Facts, _catalog, AsLearner(), _clock)
            .Handle(new GetMyMissionsQuery(), default)).Value;

        Assert.Equal("Mission.NotFound", foreign.Error.Code);
        Assert.Equal("Mission.NotFound", otherTeacherClose.Error.Code);
        Assert.Equal("Mission.Closed", closed.Error.Code);
        Assert.Equal(("Closed", false, true), (mine.Single().Status, mine.Single().CanComplete, mine.Single().Goals.Single().IsDone));
    }

    // ---- Badges ----

    [Fact]
    public async Task Badges_are_earned_from_records_and_claimed_once()
    {
        var locked = await Claim("first");
        await Play("crop-water");
        var claimed = await Claim("first");
        var again = await Claim("first");
        var unknown = await Claim("nope");

        Assert.Equal("Badge.NotEarned", locked.Error.Code);
        Assert.Equal((5, false, "Claimed"), (claimed.Value.PointsAwarded, claimed.Value.IsReplay, claimed.Value.Badge.Status));
        Assert.Equal((5, true), (again.Value.PointsAwarded, again.Value.IsReplay));
        Assert.Equal("Badge.NotFound", unknown.Error.Code);
        Assert.Equal(5 + 5, _ledger.TotalFor(_learner));
    }

    [Fact]
    public async Task Parallel_badge_claims_pay_once()
    {
        await Play("crop-water", challenge: true, seconds: 3);   // gold

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Claim("gold"))));

        Assert.Single(results, r => !r.Value.IsReplay);
        Assert.Equal(5 + 10 + 7, _ledger.TotalFor(_learner));   // decision + gold medal tiers + badge
        Assert.Equal(1, _owned.Count);
    }

    [Fact]
    public async Task Badge_list_shows_progress_and_mission_badges_follow_missions()
    {
        var mission = (await Assign(new[] { new GoalRequest("CompleteActivity", null, 1) })).Value;
        await Play("crop-soil");
        await Complete(mission.Id);

        var list = await new GetBadgesQueryHandler(new Badges(), _owned, Facts, _catalog, AsLearner()).Handle(new GetBadgesQuery(), default);

        Assert.Equal(new[] { "Earned", "Locked", "Earned" }, list.Select(b => b.Status));
        Assert.Equal("Earn a Gold challenge medal (or better)", list[1].Goals.Single().Description);
    }
}
