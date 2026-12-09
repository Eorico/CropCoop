using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.Events;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;

namespace Domain.Learning.Entities;

// A learner's run through one activity. One answer per decision point; the server judges each
// answer and times it (from the start, or from the previous answer). Done when all are answered.
public sealed class AttemptSession : AggregateRoot<AttemptId>
{
    private readonly List<DecisionResponse> _responses = new();

    public LearnerId LearnerId { get; private set; }
    public string ActivityCode { get; private set; } = default!;
    public int ActivityVersion { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public int MaxScore { get; private set; }
    public AttemptMode Mode { get; private set; }
    public IReadOnlyList<DecisionResponse> Responses => _responses.AsReadOnly();

    public bool IsCompleted => CompletedAtUtc is not null;
    public int Score => _responses.Sum(r => r.PointsEarned);

    private AttemptSession() { }

    public static AttemptSession Start(LearnerId learnerId, Activity activity, DateTime nowUtc,
        AttemptMode mode = AttemptMode.Practice)
    {
        if (learnerId.Value == Guid.Empty) throw new DomainException("An attempt needs a learner.");
        return new AttemptSession
        {
            Id = AttemptId.New(),
            LearnerId = learnerId,
            ActivityCode = activity.Code,
            ActivityVersion = activity.Version,
            StartedAtUtc = nowUtc,
            MaxScore = activity.MaxPoints,
            Mode = mode
        };
    }

    public static AttemptSession FromPersistence(AttemptId id, LearnerId learnerId, string activityCode,
        int activityVersion, DateTime startedAtUtc, DateTime? completedAtUtc, int maxScore,
        IEnumerable<DecisionResponse> responses, long version, AttemptMode mode = AttemptMode.Practice)
    {
        var session = new AttemptSession
        {
            Id = id,
            LearnerId = learnerId,
            ActivityCode = activityCode,
            ActivityVersion = activityVersion,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc,
            MaxScore = maxScore,
            Mode = mode
        };
        session._responses.AddRange(responses);
        session.RestoreVersion(version);
        return session;
    }

    public bool IsOwnedBy(Guid learnerId) => LearnerId.Value == learnerId;

    // A finished challenge's result, timed by the server from start to the last answer.
    public ChallengeResult? ChallengeResultFor(Activity activity)
    {
        if (Mode != AttemptMode.Challenge || CompletedAtUtc is not { } done) return null;
        var elapsed = done - StartedAtUtc;
        return new ChallengeResult(activity.ChallengeTargets.MedalFor(elapsed, Score, MaxScore), elapsed, Score, MaxScore);
    }

    public DecisionResponse? ResponseTo(string decisionPointId) =>
        _responses.FirstOrDefault(r => r.DecisionPointId == decisionPointId);

    // Judges and records one answer. Correctness comes only from the catalog's answer key.
    public DecisionResponse Answer(Activity activity, string decisionPointId, LearnerChoice choice,
        DecisionScorer scorer, DateTime nowUtc)
    {
        if (activity.Code != ActivityCode) throw new DomainException("That decision belongs to another activity.");
        if (IsCompleted) throw new DomainException("This attempt is already finished.");
        var decision = activity.FindDecision(decisionPointId)
            ?? throw new DomainException("That decision point is not part of this activity.");
        if (ResponseTo(decisionPointId) is not null) throw new DomainException("That decision point is already answered.");
        if (choice.OptionIds.Count == 0 || choice.OptionIds.Any(id => !decision.HasOption(id)))
            throw new DomainException("Pick from the options given.");

        var previous = _responses.Count == 0 ? StartedAtUtc : _responses.Max(r => r.AnsweredAtUtc);
        var elapsed = nowUtc - previous is var e && e > TimeSpan.Zero ? e : TimeSpan.Zero;
        var outcome = scorer.Score(decision, choice, elapsed);
        var points = (int)Math.Round(decision.Points * outcome.Credit, MidpointRounding.AwayFromZero);

        var response = new DecisionResponse(decision.Id, choice.OptionIds.ToList(), outcome.IsCorrect,
            outcome.Credit, points, outcome.Feedback, elapsed, nowUtc);
        _responses.Add(response);
        Raise(new DecisionAnswered(Id, LearnerId, response));

        if (activity.DecisionPoints.All(d => ResponseTo(d.Id) is not null))
        {
            CompletedAtUtc = nowUtc;
            Raise(new AttemptCompleted(Id, LearnerId, ActivityCode, Score, MaxScore));
        }
        return response;
    }
}
