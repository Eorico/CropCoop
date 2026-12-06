using System.Net;
using System.Net.Http.Json;
using Application.Features.Identity.DTOs;

namespace API.Tests;

// RBAC + ownership: a learner sees only self; a teacher only their own section(s).
public class AuthorizationScopeTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public AuthorizationScopeTests(ApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Learner_cannot_use_teacher_endpoints()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);

        var list = await _client.GetWithTokenAsync("/api/v1/teacher/sections", learner.AccessToken);
        var roster = await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/learners", learner.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, roster.StatusCode);
    }

    [Fact]
    public async Task Anonymous_callers_cannot_use_teacher_endpoints()
    {
        var response = await _client.GetWithTokenAsync("/api/v1/teacher/sections", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Teacher_sees_own_roster_but_another_teachers_section_is_404()
    {
        var ana = await _client.SignUpTeacherAsync();
        var ben = await _client.SignUpTeacherAsync();
        var anasSection = await _client.CreateSectionAsync(ana.AccessToken);
        var bensSection = await _client.CreateSectionAsync(ben.AccessToken);
        await _client.SignUpLearnerAsync(anasSection.JoinCode);
        await _client.SignUpLearnerAsync(bensSection.JoinCode);

        var own = await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{anasSection.Id}/learners", ana.AccessToken);
        var other = await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{bensSection.Id}/learners", ana.AccessToken);
        var mine = await _client.GetWithTokenAsync("/api/v1/teacher/sections", ana.AccessToken);

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Single((await own.Content.ReadFromJsonAsync<List<SectionLearnerResponse>>())!);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        var sections = (await mine.Content.ReadFromJsonAsync<List<SectionResponse>>())!;
        Assert.Equal(anasSection.Id, Assert.Single(sections).Id);
    }

    [Fact]
    public async Task Me_only_ever_returns_the_callers_own_profile()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var juan = await _client.SignUpLearnerAsync(section.JoinCode);
        var maria = await _client.SignUpLearnerAsync(section.JoinCode);

        var asJuan = (await (await _client.GetWithTokenAsync("/api/v1/me", juan.AccessToken)).Content.ReadFromJsonAsync<MeResponse>())!;
        var asMaria = (await (await _client.GetWithTokenAsync("/api/v1/me", maria.AccessToken)).Content.ReadFromJsonAsync<MeResponse>())!;

        Assert.Equal(juan.User.Id, asJuan.Id);
        Assert.Equal(maria.User.Id, asMaria.Id);
    }
}
