using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PMS.IntegrationTests;

public sealed class ApiSmokeTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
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
    public async Task Unknown_route_returns_problem_details()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/does-not-exist", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private sealed record SystemInfoDto(string Name, string Version, string Environment, DateTimeOffset ServerTimeUtc);

    private sealed record AppraisalStateDto(string Status, int Value, bool IsTerminal, IReadOnlyList<string> NextStates);
}
