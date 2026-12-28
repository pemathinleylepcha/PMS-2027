using System.Net;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the server-rendered skeleton pages: they are anonymous, show published templates only, and
/// render one field per schema entry.
/// </summary>
public sealed class FormViewTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "id": "employee-information",
              "title": "Employee Information",
              "fields": [
                { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true },
                { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
                { "name": "remarks", "type": "textarea", "label": "Remarks", "maxLength": 2000 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Index_lists_a_published_template_without_a_token()
    {
        using var client = factory.CreateClient();
        var template = await CreatePublishedAsync(client);

        using var response = await client.GetAsync(new Uri("/forms", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<h1>Appraisal form</h1>", html, StringComparison.Ordinal);
        Assert.Contains(template.Title, html, StringComparison.Ordinal);
        Assert.Contains($"/forms/{template.Id}", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Details_renders_every_field_of_the_schema()
    {
        using var author = factory.CreateClient();
        var template = await CreatePublishedAsync(author);

        // A separate client, so the page is fetched without the cookie that publishing left behind.
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Employee Information", html, StringComparison.Ordinal);
        Assert.Matches("<select[^>]*id=\"performanceRating\"", html);

        foreach (var option in new[] { "1", "2", "3", "4", "5" })
        {
            Assert.Contains($"<option value=\"{option}\">", html, StringComparison.Ordinal);
        }

        Assert.Contains("<textarea", html, StringComparison.Ordinal);
        Assert.Contains("id=\"remarks\"", html, StringComparison.Ordinal);
        Assert.Contains("disabled=\"disabled\"", html, StringComparison.Ordinal);
        Assert.Matches("<button type=\"submit\"[^>]*disabled=\"disabled\"", html);
    }

    [Fact]
    public async Task Details_hides_a_draft()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var draft = await TestApi.PostAsync<TemplateDto>(client, token, "/api/forms/templates", CreateBody());

        Assert.NotNull(draft);

        using var response = await client.GetAsync(new Uri($"/forms/{draft.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Details_returns_404_for_an_unknown_id()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            new Uri($"/forms/{Guid.CreateVersion7()}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static object CreateBody() => new
    {
        key = $"view-{Guid.CreateVersion7():N}",
        title = "Employee Review",
        description = "Skeleton view",
        schema = Parse()
    };

    private static JsonElement Parse()
    {
        using var document = JsonDocument.Parse(SchemaJson);

        return document.RootElement.Clone();
    }

    private async Task<TemplateDto> CreatePublishedAsync(HttpClient client)
    {
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(client, token, "/api/forms/templates", CreateBody());

        Assert.NotNull(created);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);

        return published;
    }

    private sealed record TemplateDto(Guid Id, string Title, string Status);
}
