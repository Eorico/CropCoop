using Application.Behaviors.Authorization;
using Application.Behaviors.Caching;
using MediatR;

namespace Application.Tests;

public class PipelineBehaviorTests
{
    private sealed record TeacherOnlyRequest : IRequest<string>, IAuthorizedRequest
    {
        public IReadOnlyCollection<string> RequiredRoles => new[] { "Teacher" };
    }

    private sealed record CachedQuery(string CacheKey) : IRequest<int>, ICacheableQuery
    {
        public TimeSpan? Expiration => TimeSpan.FromMinutes(1);
    }

    [Fact]
    public async Task Authorization_rejects_anonymous_callers()
    {
        var behavior = new AuthorizationBehavior<TeacherOnlyRequest, string>(new FakeCurrentUser());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            behavior.Handle(new TeacherOnlyRequest(), () => Task.FromResult("ok"), CancellationToken.None));
    }

    [Fact]
    public async Task Authorization_rejects_wrong_role()
    {
        var learner = new FakeCurrentUser { IsAuthenticated = true, Role = "Learner" };
        var behavior = new AuthorizationBehavior<TeacherOnlyRequest, string>(learner);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            behavior.Handle(new TeacherOnlyRequest(), () => Task.FromResult("ok"), CancellationToken.None));
    }

    [Fact]
    public async Task Authorization_allows_matching_role()
    {
        var teacher = new FakeCurrentUser { IsAuthenticated = true, Role = "Teacher" };
        var behavior = new AuthorizationBehavior<TeacherOnlyRequest, string>(teacher);

        var response = await behavior.Handle(new TeacherOnlyRequest(), () => Task.FromResult("ok"), CancellationToken.None);

        Assert.Equal("ok", response);
    }

    [Fact]
    public async Task Caching_runs_the_handler_once_per_key()
    {
        var cache = new DictionaryCache();
        var behavior = new CachingBehavior<CachedQuery, int>(cache);
        var calls = 0;
        Task<int> Handler() => Task.FromResult(++calls);

        var first = await behavior.Handle(new CachedQuery("k"), Handler, CancellationToken.None);
        var second = await behavior.Handle(new CachedQuery("k"), Handler, CancellationToken.None);

        Assert.Equal(1, first);
        Assert.Equal(1, second);
        Assert.Equal(1, calls);
    }
}
