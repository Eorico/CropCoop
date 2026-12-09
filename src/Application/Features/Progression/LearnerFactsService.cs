using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Features.Gamification.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;
using Domain.Progression.ValueObjects;

namespace Application.Features.Progression;

// Gathers what a learner has done from the server's own records: finished attempts, harvests,
// egg collections, completed missions and level. Missions and badges are judged against these.
public sealed class LearnerFactsService
{
    private readonly IAttemptSessionRepository _attempts;
    private readonly ICropRepository _crops;
    private readonly IChickenRepository _chickens;
    private readonly IMissionCompletionRepository _completions;
    private readonly IActivityCatalog _activities;
    private readonly ProgressionService _progression;

    public LearnerFactsService(IAttemptSessionRepository attempts, ICropRepository crops, IChickenRepository chickens,
        IMissionCompletionRepository completions, IActivityCatalog activities, ProgressionService progression)
    {
        _attempts = attempts;
        _crops = crops;
        _chickens = chickens;
        _completions = completions;
        _activities = activities;
        _progression = progression;
    }

    public IReadOnlyCollection<string> ActivityCodes => _activities.All.Select(a => a.Code).ToList();

    public async Task<LearnerFacts> GatherAsync(LearnerId learnerId, CancellationToken ct)
    {
        var standing = await _progression.StandingAsync(learnerId, ct);

        var activities = (await _attempts.ListCompletedAsync(learnerId, ct))
            .Select(a =>
            {
                var activity = _activities.Find(a.ActivityCode);
                var medal = activity is null ? ChallengeMedal.None : a.ChallengeResultFor(activity)?.Medal ?? ChallengeMedal.None;
                return new CompletedActivity(a.ActivityCode, a.Score, a.MaxScore, medal, a.CompletedAtUtc!.Value);
            })
            .ToList();

        var harvests = (await _crops.ListHarvestedByOwnerAsync(learnerId, ct))
            .Where(c => c.HarvestedAtUtc is not null)
            .Select(c => new HarvestFact(c.CropCode, c.HarvestedQuantity ?? 0, c.HarvestedAtUtc!.Value))
            .ToList();

        var eggs = (await _chickens.ListByOwnerAsync(learnerId, ct))
            .SelectMany(c => c.CollectionLog)
            .Select(e => new EggFact(e.Eggs, e.AtUtc))
            .ToList();

        var missions = (await _completions.ListByLearnerAsync(learnerId, ct)).Select(m => m.CompletedAtUtc).ToList();

        return new LearnerFacts(activities, harvests, eggs, missions, standing.Level.Number);
    }
}
