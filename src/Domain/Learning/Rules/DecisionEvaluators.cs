using Domain.Common;
using Domain.Learning.ValueObjects;

namespace Domain.Learning.Rules;

// Judges one kind of decision. A new kind of decision = a new evaluator; nothing else changes (OCP).
public interface IDecisionEvaluator
{
    DecisionKind Kind { get; }
    DecisionOutcome Evaluate(DecisionPoint decision, LearnerChoice choice);
}

public sealed class SingleChoiceEvaluator : IDecisionEvaluator
{
    public DecisionKind Kind => DecisionKind.SingleChoice;

    public DecisionOutcome Evaluate(DecisionPoint d, LearnerChoice c) =>
        Judge.AllOrNothing(d, c.OptionIds.Count == 1 && c.OptionIds[0] == d.AnswerKey[0]);
}

public sealed class MultipleChoiceEvaluator : IDecisionEvaluator
{
    public DecisionKind Kind => DecisionKind.MultipleChoice;

    public DecisionOutcome Evaluate(DecisionPoint d, LearnerChoice c) =>
        Judge.AllOrNothing(d, c.OptionIds.ToHashSet().SetEquals(d.AnswerKey));
}

public sealed class OrderedStepsEvaluator : IDecisionEvaluator
{
    public DecisionKind Kind => DecisionKind.OrderedSteps;

    public DecisionOutcome Evaluate(DecisionPoint d, LearnerChoice c) =>
        Judge.AllOrNothing(d, c.OptionIds.SequenceEqual(d.AnswerKey));
}

// Partial credit: each right pick counts, each wrong pick takes one away. Correct only if exact.
public sealed class IdentificationEvaluator : IDecisionEvaluator
{
    public DecisionKind Kind => DecisionKind.Identification;

    public DecisionOutcome Evaluate(DecisionPoint d, LearnerChoice c)
    {
        var picked = c.OptionIds.ToHashSet();
        var right = picked.Count(d.AnswerKey.Contains);
        var wrong = picked.Count - right;
        var credit = Math.Clamp((right - wrong) / (double)d.AnswerKey.Count, 0, 1);
        var exact = picked.SetEquals(d.AnswerKey);
        return new DecisionOutcome(exact, exact ? 1 : credit, exact ? d.CorrectFeedback : d.IncorrectFeedback);
    }
}

internal static class Judge
{
    public static DecisionOutcome AllOrNothing(DecisionPoint d, bool correct) =>
        new(correct, correct ? 1 : 0, correct ? d.CorrectFeedback : d.IncorrectFeedback);
}

// Picks the evaluator for a decision's kind and applies the time limit. Used by AttemptSession.
public sealed class DecisionScorer
{
    private readonly IReadOnlyDictionary<DecisionKind, IDecisionEvaluator> _evaluators;

    public DecisionScorer(IEnumerable<IDecisionEvaluator> evaluators) =>
        _evaluators = evaluators.ToDictionary(e => e.Kind);

    public static DecisionScorer Default { get; } = new(new IDecisionEvaluator[]
    {
        new SingleChoiceEvaluator(), new MultipleChoiceEvaluator(),
        new OrderedStepsEvaluator(), new IdentificationEvaluator()
    });

    public DecisionOutcome Score(DecisionPoint decision, LearnerChoice choice, TimeSpan elapsed)
    {
        if (!_evaluators.TryGetValue(decision.Kind, out var evaluator))
            throw new DomainException($"No evaluator for {decision.Kind} decisions.");

        var outcome = evaluator.Evaluate(decision, choice);
        if (decision.TimeLimit is { } limit && elapsed > limit)
            return outcome with
            {
                Credit = 0,
                Feedback = $"{outcome.Feedback} You took longer than the {limit.TotalSeconds:0}-second limit, so this one earns no points."
            };
        return outcome;
    }
}
