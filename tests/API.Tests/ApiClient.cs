using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Identity.DTOs;

namespace API.Tests;

// Small helpers for the sign-up flows the tests repeat.
internal static class ApiClient
{
    public static async Task<AuthResponse> SignUpTeacherAsync(this HttpClient client, string? email = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register/teacher", new
        {
            name = "Teacher Ana",
            email = email ?? $"teacher-{Guid.NewGuid():N}@example.com",
            password = "teacher-pass-1",
            inviteCode = ApiFactory.InviteCode
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static async Task<SectionResponse> CreateSectionAsync(this HttpClient client, string teacherToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/teacher/sections")
        {
            Content = JsonContent.Create(new { name = "BTVTED 4A" })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", teacherToken);
        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SectionResponse>())!;
    }

    public static Task<HttpResponseMessage> SignUpLearnerRawAsync(this HttpClient client, string joinCode, string email) =>
        client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            name = "Juan Dela Cruz",
            email,
            password = "secret123",
            sectionCode = joinCode
        });

    public static async Task<AuthResponse> SignUpLearnerAsync(this HttpClient client, string joinCode, string? email = null)
    {
        var response = await client.SignUpLearnerRawAsync(joinCode, email ?? $"learner-{Guid.NewGuid():N}@example.com");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static Task<HttpResponseMessage> GetWithTokenAsync(this HttpClient client, string url, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request);
    }
}
