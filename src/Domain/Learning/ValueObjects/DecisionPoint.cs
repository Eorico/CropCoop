using Domain.Common;

namespace Domain.Learning.ValueObjects;

public sealed record DecisionOption(string Id, string Text);

// One condition, its options, the answer key and the explanation. Catalog content.
// The answer key and feedback never go to the client before the learner has answered.
public sealed record DecisionPoint
{
    public string Id { get; }
    public string Prompt { get; }
    public DecisionKind Kind { get; }
    public IReadOnlyList<DecisionOption> Options { get; }
    public IReadOnlyList<string> AnswerKey { get; }
    public int Points { get; }
    public string CorrectFeedback { get; }
    public string IncorrectFeedback { get; }
    public TimeSpan? TimeLimit { get; }

    public DecisionPoint(string id, string prompt, DecisionKind kind, IReadOnlyList<DecisionOption> options,
        IReadOnlyList<string> answerKey, int points, string correctFeedback, string incorrectFeedback,
        TimeSpan? timeLimit = null)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new DomainException("A decision point needs an id.");
        if (options.Count < 2) throw new DomainException($"Decision '{id}' needs at least two options.");
        if (options.Select(o => o.Id).Distinct().Count() != options.Count)
            throw new DomainException($"Decision '{id}' has duplicate option ids.");
        if (answerKey.Count == 0 || answerKey.Any(k => options.All(o => o.Id != k)))
            throw new DomainException($"Decision '{id}' has an answer key that is not among its options.");
        if (kind == DecisionKind.SingleChoice && answerKey.Count != 1)
            throw new DomainException($"Single-choice decision '{id}' needs exactly one answer.");
        if (kind == DecisionKind.OrderedSteps && answerKey.Count != options.Count)
            throw new DomainException($"Ordered-steps decision '{id}' must order every option.");
        if (points < 0) throw new DomainException("Points cannot be negative.");
        if (timeLimit is { } t && t <= TimeSpan.Zero) throw new DomainException("A time limit must be positive.");

        Id = id;
        Prompt = prompt;
        Kind = kind;
        Options = options;
        AnswerKey = answerKey;
        Points = points;
        CorrectFeedback = correctFeedback;
        IncorrectFeedback = incorrectFeedback;
        TimeLimit = timeLimit;
    }

    public bool HasOption(string optionId) => Options.Any(o => o.Id == optionId);
}

// What the learner picked: option ids (in order, for ordered steps). Nothing else is trusted.
public sealed record LearnerChoice(IReadOnlyList<string> OptionIds);

// The judgement: right or wrong, how much credit (0..1), and the explanation.
public sealed record DecisionOutcome(bool IsCorrect, double Credit, string Feedback);
