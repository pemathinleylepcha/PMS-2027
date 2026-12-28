using System.Net;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the participation rule: a person is assigned exactly one form rather than choosing from a
/// catalogue, and the roles that only review or administer never fill a form at all.
/// </summary>
public sealed class AssignedFormTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "id": "teaching",
              "title": "Teaching",
              "fields": [
                { "name": "lectures", "type": "number", "label": "Lectures delivered", "required": true, "maxMarks": 50 }
              ]
            }
          ]
        }
        """;

    private static readonly string[] FacultyRoles = ["Faculty"];

    [Fact]
    public async Task A_faculty_member_sees_only_the_form_assigned_to_them()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            token,
            "/api/forms/templates");

        Assert.NotNull(templates);
        Assert.Single(templates);
        Assert.Equal("appraisal-teaching-only", templates[0].Key);
    }

    [Fact]
    public async Task An_administrator_still_sees_every_template()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await CreatePublishedAsync(client, token, $"extra-{Guid.CreateVersion7():N}");

        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            token,
            "/api/forms/templates");

        Assert.NotNull(templates);
        Assert.True(templates.Count > 1, $"Expected more than one template, got {templates.Count}.");
    }

    [Fact]
    public async Task Submitting_a_form_that_is_not_assigned_is_refused()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var other = await CreatePublishedAsync(client, adminToken, $"other-{Guid.CreateVersion7():N}");

        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/forms/templates/{other.Id}/submissions",
            new { data = new Dictionary<string, object>() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("FORM_NOT_ASSIGNED_TO_YOU", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_passive_role_never_fills_a_form()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, adminToken, "appraisal-teaching-only");

        var deanToken = await TestApi.SignInAsync(factory, client, "dean@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            deanToken,
            HttpMethod.Post,
            $"/api/forms/templates/{templateId}/submissions",
            new { data = new Dictionary<string, object>() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("FORM_ROLE_PASSIVE", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_person_without_an_assignment_is_told_so()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, adminToken, "appraisal-teaching-only");

        var email = $"unassigned-{Guid.CreateVersion7():N}@pms.local";

        var created = await TestApi.PostAsync<UserDto>(
            client,
            adminToken,
            "/api/users",
            new
            {
                email,
                firstName = "Una",
                middleName = (string?)null,
                lastName = "Assigned",
                employeeNumber = $"EMP-{Guid.CreateVersion7():N}",
                department = "Computer Science",
                designation = "Assistant Professor",
                phone = (string?)null,
                photoPath = (string?)null,
                reportsToUserId = (Guid?)null,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = (string?)null,
                markingDataPath = (string?)null,
                isActive = true,
                roles = FacultyRoles
            });

        Assert.NotNull(created);

        var token = await TestApi.SignInAsync(factory, client, email);

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            $"/api/forms/templates/{templateId}/submissions",
            new { data = new Dictionary<string, object>() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("FORM_NOT_ASSIGNED", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_assigned_form_can_still_be_submitted()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var templateId = await TemplateIdAsync(client, token, "appraisal-teaching-only");

        var schema = await TestApi.GetAsync<TemplateDetailDto>(
            client,
            token,
            $"/api/forms/templates/{templateId}");

        Assert.NotNull(schema);

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            $"/api/forms/templates/{templateId}/submissions",
            new { data = Answers(schema.Schema) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>
    /// A full answer set for the template, so the submission passes schema validation. Every field is
    /// required, so a partial set would be refused for the wrong reason.
    /// </summary>
    private static Dictionary<string, object> Answers(JsonElement schema)
    {
        var answers = new Dictionary<string, object>(StringComparer.Ordinal);

        foreach (var section in schema.GetProperty("sections").EnumerateArray())
        {
            foreach (var field in section.GetProperty("fields").EnumerateArray())
            {
                var name = field.GetProperty("name").GetString()!;
                var type = field.GetProperty("type").GetString()!;

                answers[name] = type switch
                {
                    "number" => field.TryGetProperty("maxMarks", out var maxMarks)
                        ? maxMarks.GetDecimal()
                        : 1m,
                    "proof" => new Dictionary<string, object> { ["kind"] = "link", ["url"] = "https://example.test/evidence" },
                    "select" => field.GetProperty("options")[0].GetString() ?? "1",
                    _ => "Submitted by an integration test."
                };
            }
        }

        return answers;
    }

    private static async Task<TemplateDto> CreatePublishedAsync(HttpClient client, string token, string key)
    {
        var created = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            "/api/forms/templates",
            new
            {
                key,
                title = "Assigned form test",
                description = "Integration test",
                schema = Parse()
            });

        Assert.NotNull(created);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);

        return published;
    }

    private static async Task<Guid> TemplateIdAsync(HttpClient client, string token, string key)
    {
        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            token,
            "/api/forms/templates");

        Assert.NotNull(templates);

        var match = templates.FirstOrDefault(template => template.Key == key);

        Assert.NotNull(match);

        return match.Id;
    }

    private static JsonElement Parse()
    {
        using var document = JsonDocument.Parse(SchemaJson);

        return document.RootElement.Clone();
    }

    private sealed record TemplateDto(Guid Id, string Key, string Title, string Status);

    private sealed record TemplateDetailDto(Guid Id, string Key, JsonElement Schema);

    private sealed record UserDto(Guid Id, string Email, string Initials, string? AssignedFormKey);
}
