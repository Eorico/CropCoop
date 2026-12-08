using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.Events;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;

namespace Domain.Tests;

public class DecisionEvaluatorTests
{
    private static readonly DecisionOption[] Abcd =
        { new("a", "A"), new("b", "B"), new("c", "C"), new("d", "D") };

    private static DecisionPoint Decision(DecisionKind kind, string[] key, int points = 10, TimeSpan? limit = null) =>
        new("q", "Prompt?", kind, Abcd, key, points, "right!", "wrong!", limit);

    private static LearnerChoice Pick(params string[] ids) => new(ids);

    [Fact]
    public void Single_choice_needs_the_one_right_option()
    {
        var d = Decision(DecisionKind.SingleChoice, new[] { "b" });
        var e = new SingleChoiceEvaluator();

        Assert.Equal(new DecisionOutcome(true, 1, "right!"), e.Evaluate(d, Pick("b")));
        Assert.Equal(new DecisionOutcome(false, 0, "wrong!"), e.Evaluate(d, Pick("a")));
        Assert.False(e.Evaluate(d, Pick("b", "a")).IsCorrect);
    }

    [Fact]
    public void Multiple_choice_needs_exactly_the_right_set_in_any_order()
    {
        var d = Decision(DecisionKind.MultipleChoice, new[] { "a", "c" });
        var e = new MultipleChoiceEvaluator();

        Assert.True(e.Evaluate(d, Pick("c", "a")).IsCorrect);
        Assert.False(e.Evaluate(d, Pick("a")).IsCorrect);
        Assert.False(e.Evaluate(d, Pick("a", "c", "d")).IsCorrect);
    }

    [Fact]
    public void Ordered_steps_need_the_exact_order()
    {
        var d = Decision(DecisionKind.OrderedSteps, new[] { "c", "a", "d", "b" });
        var e = new OrderedStepsEvaluator();

        Assert.True(e.Evaluate(d, Pick("c", "a", "d", "b")).IsCorrect);
        Assert.False(e.Evaluate(d, Pick("a", "c", "d", "b")).IsCorrect);
        Assert.False(e.Evaluate(d, Pick("c", "a", "d")).IsCorrect);
    }

    [Theory]
    [InlineData(new[] { "a", "b", "c" }, true, 1.0)]
    [InlineData(new[] { "a", "b" }, false, 2 / 3.0)]
    [InlineData(new[] { "a", "b", "d" }, false, 1 / 3.0)]   // two right, one wrong
    [InlineData(new[] { "d" }, false, 0.0)]
    public void Identification_gives_partial_credit(string[] picked, bool correct, double credit)
    {
        var d = Decision(DecisionKind.Identification, new[] { "a", "b", "c" });

        var outcome = new IdentificationEvaluator().Evaluate(d, new LearnerChoice(picked));

        Assert.Equal(correct, outcome.IsCorrect);
        Assert.Equal(credit, outcome.Credit, 6);
    }

    [Fact]
    public void Scorer_uses_the_evaluator_for_the_kind_and_applies_the_time_limit()
    {
        var d = Decision(DecisionKind.SingleChoice, new[] { "a" }, limit: TimeSpan.FromSeconds(30));

        var inTime = DecisionScorer.Default.Score(d, Pick("a"), TimeSpan.FromSeconds(29));
        var late = DecisionScorer.Default.Score(d, Pick("a"), TimeSpan.FromSeconds(31));

        Assert.Equal(1, inTime.Credit);
        Assert.True(late.IsCorrect);
        Assert.Equal(0, late.Credit);
        Assert.Contains("30-second limit", late.Feedback);
    }

    [Fact]
    public void Scorer_without_an_evaluator_for_a_kind_refuses()
    {
        var scorer = new DecisionScorer(new IDecisionEvaluator[] { new SingleChoiceEvaluator() });
        Assert.Throws<DomainException>(() =>
            scorer.Score(Decision(DecisionKind.MultipleChoice, new[] { "a" }), Pick("a"), TimeSpan.Zero));
    }

    [Fact]
    public void Bad_decision_definitions_are_rejected()
    {
        Assert.Throws<DomainException>(() => Decision(DecisionKind.SingleChoice, new[] { "a", "b" }));
        Assert.Throws<DomainException>(() => Decision(DecisionKind.SingleChoice, new[] { "z" }));
        Assert.Throws<DomainException>(() => Decision(DecisionKind.OrderedSteps, new[] { "a", "b" }));
        Assert.Throws<DomainException>(() => new PointAward(LearnerId.New(), 0, "k", "r", DateTime.UtcNow));
        Assert.Throws<DomainException>(() => new PointAward(LearnerId.New(), 5, " ", "r", DateTime.UtcNow));
    }
}

public class AttemptSessionTests
{
    private static readonly DateTime T0 = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);

    private static readonly Activity Activity = new("act", 1, "Act", "C", "D", new[]
    {
        new DecisionPoint("q1", "?", DecisionKind.SingleChoice, new DecisionOption[] { new("a", "A"), new("b", "B") },
            new[] { "a" }, 5, "yes", "no"),
        new DecisionPoint("q2", "?", DecisionKind.SingleChoice, new DecisionOption[] { new("a", "A"), new("b", "B") },
            new[] { "b" }, 3, "yes", "no", TimeSpan.FromSeconds(10)),
    }, completionBonus: 10);

    private static AttemptSession Start() => AttemptSession.Start(LearnerId.New(), Activity, T0);

    private static DecisionResponse Answer(AttemptSession s, string q, string pick, double secondsFromStart) =>
        s.Answer(Activity, q, new LearnerChoice(new[] { pick }), DecisionScorer.Default, T0.AddSeconds(secondsFromStart));

    [Fact]
    public void Answers_are_judged_scored_and_timed_by_the_server()
    {
        var s = Start();

        var r1 = Answer(s, "q1", "a", 20);
        var r2 = Answer(s, "q2", "b", 25);

        Assert.True(r1.IsCorrect);
        Assert.Equal(5, r1.PointsEarned);
        Assert.Equal(TimeSpan.FromSeconds(20), r1.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(5), r2.Elapsed);    // timed from the previous answer
        Assert.Equal(3, r2.PointsEarned);
        Assert.True(s.IsCompleted);
        Assert.Equal(8, s.Score);
        Assert.Equal(8, s.MaxScore);
        Assert.Contains(s.DomainEvents, e => e is AttemptCompleted);
    }

    [Fact]
    public void Wrong_and_late_answers_earn_nothing()
    {
        var s = Start();
        Assert.Equal(0, Answer(s, "q1", "b", 1).PointsEarned);
        Assert.Equal(0, Answer(s, "q2", "b", 60).PointsEarned);   // correct but over the 10s limit
        Assert.Equal(0, s.Score);
    }

    [Fact]
    public void One_answer_per_decision_point_and_none_after_completion()
    {
        var s = Start();
        Answer(s, "q1", "a", 1);

        Assert.Throws<DomainException>(() => Answer(s, "q1", "b", 2));
        Answer(s, "q2", "b", 3);
        Assert.True(s.IsCompleted);
        Assert.Throws<DomainException>(() => Answer(s, "q2", "a", 4));
    }

    [Fact]
    public void Unknown_decisions_and_options_are_rejected()
    {
        var s = Start();
        Assert.Throws<DomainException>(() => Answer(s, "nope", "a", 1));
        Assert.Throws<DomainException>(() => Answer(s, "q1", "z", 1));
        Assert.Empty(s.Responses);
    }
}
