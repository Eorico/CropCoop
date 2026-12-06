using Application.Abstractions.Persistence;
using Application.Abstractions.Security;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Repositories;
using Infrastructure.Security;

namespace Infrastructure.Tests;

public class MongoRepositoryTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;
    public MongoRepositoryTests(MongoFixture mongo) => _mongo = mongo;

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    [MongoFact]
    public async Task Learner_round_trips_every_field()
    {
        var repo = new LearnerRepository(_mongo.Context);
        var learner = Learner.Register("Juan", SectionId.New(), Email.Create(UniqueEmail()), "hash");
        learner.AwardPoints(15);

        await repo.AddAsync(learner, default);
        var loaded = await repo.GetByIdAsync(learner.Id, default);

        Assert.NotNull(loaded);
        Assert.Equal(learner.Id, loaded.Id);
        Assert.Equal(learner.SectionId, loaded.SectionId);
        Assert.Equal(learner.Email, loaded.Email);
        Assert.Equal(15, loaded.Points);
        Assert.Equal(learner.CreatedAtUtc, loaded.CreatedAtUtc, TimeSpan.FromMilliseconds(1));
    }

    [MongoFact]
    public async Task Unique_email_index_blocks_a_second_learner()
    {
        var repo = new LearnerRepository(_mongo.Context);
        var email = UniqueEmail();
        await repo.AddAsync(Learner.Register("A", SectionId.New(), Email.Create(email), "h"), default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() =>
            repo.AddAsync(Learner.Register("B", SectionId.New(), Email.Create(email), "h"), default));
    }

    [MongoFact]
    public async Task Sections_are_found_by_join_code_and_listed_per_teacher()
    {
        var repo = new SectionRepository(_mongo.Context);
        var teacher = TeacherId.New();
        var section = Section.Create("4A", teacher, JoinCode.New());

        await repo.AddAsync(section, default);

        Assert.Equal(section.Id, (await repo.GetByJoinCodeAsync(section.JoinCode, default))!.Id);
        Assert.Single(await repo.ListByTeacherAsync(teacher, default));
        Assert.Empty(await repo.ListByTeacherAsync(TeacherId.New(), default));
    }

    [MongoFact]
    public async Task Learners_are_listed_by_section()
    {
        var repo = new LearnerRepository(_mongo.Context);
        var section = SectionId.New();
        await repo.AddAsync(Learner.Register("A", section, Email.Create(UniqueEmail()), "h"), default);
        await repo.AddAsync(Learner.Register("B", section, Email.Create(UniqueEmail()), "h"), default);
        await repo.AddAsync(Learner.Register("C", SectionId.New(), Email.Create(UniqueEmail()), "h"), default);

        Assert.Equal(2, (await repo.ListBySectionAsync(section, default)).Count);
    }

    [MongoFact]
    public async Task Refresh_token_can_be_consumed_only_once_even_concurrently()
    {
        var store = new RefreshTokenStore(_mongo.Context);
        var now = DateTime.UtcNow;
        var hash = Guid.NewGuid().ToString("N");
        await store.AddAsync(new RefreshTokenRecord(hash, Guid.NewGuid(), Role.Learner, Guid.NewGuid(), now, now.AddDays(7)), default);

        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            store.TryConsumeAsync(hash, $"next-{i}", now, default)));

        Assert.Single(attempts, a => a is not null);
        Assert.NotNull((await store.GetByHashAsync(hash, default))!.ReplacedByHash);
    }

    [MongoFact]
    public async Task Expired_or_revoked_tokens_cannot_be_consumed_and_family_revocation_hits_all()
    {
        var store = new RefreshTokenStore(_mongo.Context);
        var now = DateTime.UtcNow;
        var family = Guid.NewGuid();
        var expired = Guid.NewGuid().ToString("N");
        var active = Guid.NewGuid().ToString("N");
        await store.AddAsync(new RefreshTokenRecord(expired, Guid.NewGuid(), Role.Learner, family, now.AddDays(-8), now.AddDays(-1)), default);
        await store.AddAsync(new RefreshTokenRecord(active, Guid.NewGuid(), Role.Learner, family, now, now.AddDays(7)), default);

        Assert.Null(await store.TryConsumeAsync(expired, "x", now, default));

        await store.RevokeFamilyAsync(family, now, default);

        Assert.Null(await store.TryConsumeAsync(active, "y", now, default));
        Assert.NotNull((await store.GetByHashAsync(active, default))!.RevokedAtUtc);
    }
}
