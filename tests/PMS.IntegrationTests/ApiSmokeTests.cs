using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace PMS.IntegrationTests;

public sealed class ApiSmokeTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Liveness_endpoint_reports_healthy()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task System_info_returns_build_identity()
    {
        using var client = factory.CreateClient();

        var info = await client.GetFromJsonAsync<SystemInfoDto>("/api/system/info");

        Assert.NotNull(info);
        Assert.Equal("PMS-2027 API", info.Name);
        Assert.False(string.IsNullOrWhiteSpace(info.Version));
        Assert.NotEqual(default, info.ServerTimeUtc);
    }

    [Fact]
    public async Task Appraisal_states_expose_the_full_workflow()
    {
        using var client = factory.CreateClient();

        var states = await client.GetFromJsonAsync<List<AppraisalStateDto>>("/api/system/appraisal-states");

        Assert.NotNull(states);
        Assert.Equal(12, states.Count);

        var finalized = Assert.Single(states, state => state.Status == "Finalized");
        Assert.True(finalized.IsTerminal);
        Assert.Empty(finalized.NextStates);

        var draft = Assert.Single(states, state => state.Status == "Draft");
        Assert.Equal(["SubmittedToHod"], draft.NextStates);
    }

    [Fact]
    public async Task Correlation_id_is_echoed_on_the_response()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/system/info");
        request.Headers.Add("X-Correlation-Id", "test-correlation-123");

        using var response = await client.SendAsync(request);

        Assert.Equal("test-correlation-123", response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task Unknown_route_without_a_token_returns_401_problem_details()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/does-not-exist", UriKind.Relative));

        // Deny by default: an unmatched route is challenged before routing can reveal a 404.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_route_with_a_token_returns_404_problem_details()
    {
        using var client = factory.CreateClient();
        var accessToken = await SignInAsync(client, "faculty@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/does-not-exist");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_client_route_serves_the_spa_shell_without_a_token()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/dashboard", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("id=\"root\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_deep_client_route_serves_the_spa_shell_too()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/submissions/abc", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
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

        var body = await verify.Content.ReadFromJsonAsync<LoginResponseDto>();

        Assert.NotNull(body);

        return body.Tokens.AccessToken;
    }

    private sealed record LoginResponseDto(LoginTokensDto Tokens);

    private sealed record LoginTokensDto(string AccessToken);

    private sealed record SystemInfoDto(string Name, string Version, string Environment, DateTimeOffset ServerTimeUtc);

    private sealed record AppraisalStateDto(string Status, int Value, bool IsTerminal, IReadOnlyList<string> NextStates);
}
