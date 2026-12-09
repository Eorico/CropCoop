using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Features.Learning.Commands.StartAttempt;
using Application.Features.Learning.Commands.SubmitDecision;
using Application.Features.Learning.Common;
using Application.Features.Learning.Queries.GetAttempt;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class LearningHandlerTests
{
    private sealed class OneActivityCatalog : IActivityCatalog
    {
        public static readonly Activity Watering = new("watering", 1, "Watering", "C", "D", new[]
        {
            new DecisionPoint("q1", "Dry soil, wilting. Action?", DecisionKind.SingleChoice,
                new DecisionOption[] { new("water", "Water"), new("feed", "Fertilize") }, new[] { "water" }, 5,
                "Right: it is thirsty.", "No: water first."),
            new DecisionPoint("q2", "Pick the weeds", DecisionKind.Identification,
                new DecisionOption[] { new("w1", "Grass"), new("w2", "Sedge"), new("crop", "Pechay") },
                new[] { "w1", "w2" }, 4, "All found.", "Grass and sedge are weeds."),
        }, completionBonus: 10);

        public IReadOnlyList<Activity> All { get; } = new[] { Watering };
        public Activity? Find(string code) => All.FirstOrDefault(a => a.Code == code);
    }

    private readonly InMemoryAttemptRepository _attempts = new();
    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly OneActivityCatalog _catalog = new();
    private readonly ManualClock _clock = new();
    private readonly Learner _learner;

    public LearningHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        _learner = Learner.Register("Juan", SectionId.New(), Email.Create("juan@example.com"), "h");
        _learners.Items.Add(_learner);
    }

    private FakeCurrentUser User(LearnerId? id = null) =>
        new() { IsAuthenticated = true, Role = "Learner", UserId = (id ?? _learner.Id).Value };

    private Task<Result<Features.Learning.DTOs.AttemptResponse>> Start(LearnerId? who = null) =>
        new StartAttemptCommandHandler(_attempts, _catalog, new Application.Features.Gamification.Common.ProgressionService(_ledger, new TestProgressionCatalog()), User(who), _clock)
            .Handle(new StartAttemptCommand("watering"), default);

    private Task<Result<Features.Learning.DTOs.DecisionResultResponse>> Submit(Guid attemptId, string decision,
        params string[] options) => SubmitAs(null, attemptId, decision, options);

    private Task<Result<Features.Learning.DTOs.DecisionResultResponse>> SubmitAs(LearnerId? who, Guid attemptId,
        string decision, params string[] options) =>
        new SubmitDecisionCommandHandler(_attempts, _catalog, _ledger, DecisionScorer.Default, User(who), _clock)
            .Handle(new SubmitDecisionCommand(attemptId, decision, options), default);

    [Fact]
    public async Task Starting_twice_returns_the_same_open_attempt()
    {
        var first = await Start();
        var second = await Start();

        Assert.Equal(first.Value.Id, second.Value.Id);
        Assert.Equal(1, _attempts.Count);
        Assert.All(first.Value.Activity.DecisionPoints, d => Assert.NotEmpty(d.Options));
    }

    [Fact]
    public async Task Correct_answer_returns_feedback_and_credits_points()
    {
        var attempt = (await Start()).Value;

        var result = (await Submit(attempt.Id, "q1", "water")).Value;

        Assert.True(result.Answer.IsCorrect);
        Assert.Equal("Right: it is thirsty.", result.Answer.Feedback);
        Assert.Equal(new[] { "water" }, result.Answer.CorrectOptionIds);
        Assert.Equal(5, result.PointsAwarded);
        Assert.Equal(5, _learner.Points);
        Assert.False(result.AttemptCompleted);
    }

    [Fact]
    public async Task Wrong_answer_gets_the_explanation_and_no_points()
    {
        var attempt = (await Start()).Value;

        var result = (await Submit(attempt.Id, "q1", "feed")).Value;

        Assert.False(result.Answer.IsCorrect);
        Assert.Equal("No: water first.", result.Answer.Feedback);
        Assert.Equal(0, result.PointsAwarded);
        Assert.Equal(0, _learner.Points);
    }

    [Fact]
    public async Task A_repeated_submit_is_a_replay_and_pays_nothing_more()
    {
        var attempt = (await Start()).Value;
        await Submit(attempt.Id, "q1", "water");

        var replay = (await Submit(attempt.Id, "q1", "feed")).Value;   // a retry, even with another answer

        Assert.True(replay.IsReplay);
        Assert.True(replay.Answer.IsCorrect);    // the recorded answer stands
        Assert.Equal(5, replay.PointsAwarded);   // same result as the first time...
        Assert.Equal(5, _learner.Points);        // ...but paid only once
        Assert.Single(_ledger.Entries);
        Assert.Single((await _attempts.GetByIdAsync(new AttemptId(attempt.Id), default))!.Responses);
    }

    [Fact]
    public async Task Completion_bonus_is_paid_once_and_a_second_attempt_does_not_repay()
    {
        var first = (await Start()).Value;
        await Submit(first.Id, "q1", "water");
        var done = (await Submit(first.Id, "q2", "w1", "w2")).Value;

        Assert.True(done.AttemptCompleted);
        Assert.Equal(10, done.CompletionBonusAwarded);
        Assert.Equal(5 + 4 + 10, _learner.Points);

        var second = (await Start()).Value;           // a new attempt for practice
        Assert.NotEqual(first.Id, second.Id);
        await Submit(second.Id, "q1", "water");
        var again = (await Submit(second.Id, "q2", "w1", "w2")).Value;

        Assert.Equal(9, again.Score);                  // still scored for the learner to see
        Assert.Equal(0, again.PointsAwarded);
        Assert.Equal(0, again.CompletionBonusAwarded);
        Assert.Equal(19, _learner.Points);
        Assert.Equal(3, _ledger.Entries.Count);
    }

    [Fact]
    public async Task Partial_credit_pays_part_of_the_points()
    {
        var attempt = (await Start()).Value;
        var result = (await Submit(attempt.Id, "q2", "w1")).Value;

        Assert.False(result.Answer.IsCorrect);
        Assert.Equal(2, result.Answer.PointsEarned);   // half of 4
        Assert.Equal(2, result.PointsAwarded);
    }

    [Fact]
    public async Task Options_not_on_the_decision_are_rejected()
    {
        var attempt = (await Start()).Value;
        var result = await Submit(attempt.Id, "q1", "isCorrect=true");
        Assert.Equal(LearningErrors.InvalidChoice, result.Error);
        Assert.Equal(ErrorType.NotFound, (await Submit(attempt.Id, "q9", "water")).Error.Type);
    }

    [Fact]
    public async Task Another_learner_cannot_see_or_answer_my_attempt()
    {
        var attempt = (await Start()).Value;
        var other = LearnerId.New();

        Assert.Equal(LearningErrors.AttemptNotFound, (await SubmitAs(other, attempt.Id, "q1", "water")).Error);
        Assert.Equal(LearningErrors.AttemptNotFound, (await new GetAttemptQueryHandler(_attempts, _catalog, User(other))
            .Handle(new GetAttemptQuery(attempt.Id), default)).Error);
    }

    [Fact]
    public async Task Parallel_answers_to_one_attempt_conflict()
    {
        var attempt = (await Start()).Value;
        var a = (await _attempts.GetByIdAsync(new AttemptId(attempt.Id), default))!;
        var b = (await _attempts.GetByIdAsync(new AttemptId(attempt.Id), default))!;
        var now = DateTime.UtcNow;

        a.Answer(OneActivityCatalog.Watering, "q1", new LearnerChoice(new[] { "water" }), DecisionScorer.Default, now);
        await _attempts.UpdateAsync(a, default);
        b.Answer(OneActivityCatalog.Watering, "q1", new LearnerChoice(new[] { "feed" }), DecisionScorer.Default, now);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _attempts.UpdateAsync(b, default));
    }

    [Fact]
    public async Task The_ledger_pays_each_source_once()
    {
        var award = new Domain.Gamification.ValueObjects.PointAward(_learner.Id, 7, "test:once", "test", DateTime.UtcNow);

        Assert.True(await _ledger.AwardAsync(award, default));
        Assert.True(await _ledger.AwardAsync(award, default));    // retry, same origin: "paid", not paid again
        Assert.False(await _ledger.AwardAsync(new Domain.Gamification.ValueObjects.PointAward(
            _learner.Id, 7, "test:once", "test", DateTime.UtcNow, origin: "someone-else"), default));
        Assert.Equal(7, _learner.Points);
        Assert.Single(_ledger.Entries);
    }
}
