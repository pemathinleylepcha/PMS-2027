using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.Application.Seeding;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the administration surface: role enforcement, status reporting, seeding and user CRUD.
/// </summary>
public sealed class SysTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private static readonly string[] FacultyRole = ["Faculty"];
    private static readonly string[] HodAndDeanRoles = ["Hod", "Dean"];
    private static readonly string[] UnknownRole = ["Wizard"];
    [Fact]
    public async Task Sys_endpoints_reject_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/sys/status", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sys_endpoints_reject_a_non_administrator()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "faculty@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/sys/status");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Status_reports_the_environment_and_store()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "admin@pms.local");

        var status = await GetAsync<SysStatusDto>(client, token, "/api/sys/status");

        Assert.NotNull(status);
        Assert.Equal("InMemory", status.SeedProvider);
        Assert.Equal("InMemoryUserStore", status.IdentityStore);
        Assert.True(status.UserCount >= 6);
        Assert.Contains("Administrator", status.Roles);

        // Provider and store agree here, so no mismatch warning should be raised.
        Assert.Null(status.Warning);
    }

    [Fact]
    public async Task Seed_is_idempotent_when_run_from_the_console()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "admin@pms.local");

        var first = await PostAsync<SysSeedDto>(client, token, "/api/sys/seed");

        Assert.NotNull(first);
        Assert.Equal(0, first.UsersCreated);
        Assert.Equal(SeedData.Users.Count, first.UsersSkipped);
    }

    [Fact]
    public async Task User_crud_round_trips()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "admin@pms.local");
        var email = $"crud-{Guid.CreateVersion7():N}@pms.local";

        var created = await PostAsync<SysUserDto>(client, token, "/api/sys/users", new
        {
            email,
            displayName = "CRUD Probe",
            isActive = true,
            roles = FacultyRole
        });

        Assert.NotNull(created);
        Assert.Equal(email, created.Email);
        Assert.Equal(["Faculty"], created.Roles);

        var updated = await PutAsync<SysUserDto>(client, token, $"/api/sys/users/{created.Id}", new
        {
            displayName = "CRUD Probe Renamed",
            isActive = false,
            roles = HodAndDeanRoles
        });

        Assert.NotNull(updated);
        Assert.Equal("CRUD Probe Renamed", updated.DisplayName);
        Assert.False(updated.IsActive);
        Assert.Equal(["Hod", "Dean"], updated.Roles);

        using var delete = await SendAsync(client, token, HttpMethod.Delete, $"/api/sys/users/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var afterDelete = await SendAsync(client, token, HttpMethod.Get, $"/api/sys/users/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Creating_a_duplicate_email_returns_409()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "admin@pms.local");

        using var response = await SendAsync(client, token, HttpMethod.Post, "/api/sys/users", new
        {
            email = "faculty@pms.local",
            displayName = "Duplicate",
            isActive = true,
            roles = FacultyRole
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Creating_a_user_with_an_unknown_role_returns_400()
    {
        using var client = factory.CreateClient();
        var token = await SignInAsync(client, "admin@pms.local");

        using var response = await SendAsync(client, token, HttpMethod.Post, "/api/sys/users", new
        {
            email = $"role-{Guid.CreateVersion7():N}@pms.local",
            displayName = "Bad Role",
            isActive = true,
            roles = UnknownRole
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Console_page_is_served_without_a_token()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/sys/index.html", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("System Console", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sys_redirects_to_the_console_page()
    {
        // Auto-redirect would follow the 302 and hide the status being asserted.
        using var client = factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

        using var response = await client.GetAsync(new Uri("/sys", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/sys/index.html", response.Headers.Location?.OriginalString);
    }

    private async Task<string> SignInAsync(HttpClient client, string email)
    {
        using var start = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/start", UriKind.Relative),
            new { email });

        start.EnsureSuccessStatusCode();

        var sent = factory.Emails.LastFor(email);

        Assert.NotNull(sent);

        const string marker = "token=";
        var index = sent.PlainTextBody.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"No token in the sign-in link: {sent.PlainTextBody}");

        var token = Uri.UnescapeDataString(
            sent.PlainTextBody[(index + marker.Length)..].Split('\n', '\r')[0].Trim());

        using var verify = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/verify", UriKind.Relative),
            new { token });

        verify.EnsureSuccessStatusCode();

        var body = await verify.Content.ReadFromJsonAsync<LoginDto>();

        Assert.NotNull(body);

        return body.Tokens.AccessToken;
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string token,
        HttpMethod method,
        string path,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    private static async Task<T?> GetAsync<T>(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    private static async Task<T?> PostAsync<T>(HttpClient client, string token, string path, object? body = null)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, body);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    private static async Task<T?> PutAsync<T>(HttpClient client, string token, string path, object body)
    {
        using var response = await SendAsync(client, token, HttpMethod.Put, path, body);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    private sealed record LoginDto(LoginTokensDto Tokens);

    private sealed record LoginTokensDto(string AccessToken);

    private sealed record SysStatusDto(
        string Environment,
        string SeedProvider,
        bool SeedEnabled,
        bool EnsureSchema,
        string IdentityStore,
        int UserCount,
        IReadOnlyList<string> Roles,
        string? Warning);

    private sealed record SysSeedDto(int UsersCreated, int UsersSkipped, string Provider);

    private sealed record SysUserDto(
        Guid Id,
        string Email,
        string DisplayName,
        bool IsActive,
        IReadOnlyList<string> Roles);
}
