using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the form surface end to end: role enforcement, the draft/publish/archive lifecycle, schema
/// rejection and server-side validation of submitted answers.
/// </summary>
public sealed class FormTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "formId": "employee-review",
          "version": 1,
          "title": "Employee Performance Review",
          "sections": [
            {
              "id": "employee-information",
              "title": "Employee Information",
              "fields": [
                { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true },
                { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
                { "name": "remarks", "type": "textarea", "label": "Remarks", "required": false, "maxLength": 2000 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Forms_endpoints_reject_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/forms/templates", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Only_an_administrator_can_create_a_template()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/forms/templates",
            CreateBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_hr_officer_can_create_a_template()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            "/api/forms/templates",
            CreateBody());

        Assert.NotNull(created);
        Assert.Equal("Employee Review", created.Title);
    }

    [Fact]
    public async Task Template_lifecycle_publishes_and_archives()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(client, token, "/api/forms/templates", CreateBody());

        Assert.NotNull(created);
        Assert.Equal("Draft", created.Status);
        Assert.Equal(1, created.Version);

        var summaries = await TestApi.GetAsync<List<TemplateDto>>(client, token, "/api/forms/templates");

        Assert.NotNull(summaries);
        Assert.Equal(3, Assert.Single(summaries, template => template.Id == created.Id).FieldCount);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);
        Assert.Equal("Published", published.Status);
        Assert.NotNull(published.PublishedAt);

        using var update = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Put,
            $"/api/forms/templates/{created.Id}",
            new { title = "Changed", description = string.Empty, schema = Parse(SchemaJson) });

        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);

        var archived = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/archive");

        Assert.NotNull(archived);
        Assert.Equal("Archived", archived.Status);
    }

    [Fact]
    public async Task Published_template_accepts_a_valid_submission()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var template = await CreatePublishedAsync(client, adminToken);
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "faculty@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { performanceRating = 4, remarks = "Solid year." } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var submission = await response.Content.ReadFromJsonAsync<SubmissionDto>();

        Assert.NotNull(submission);
        Assert.Equal(template.Id, submission.TemplateId);
        Assert.StartsWith("review-", submission.TemplateKey, StringComparison.Ordinal);
        Assert.Equal("faculty@pms.local", submission.SubmittedByEmail);
        Assert.Equal(4, submission.Data.GetProperty("performanceRating").GetInt32());
    }

    [Fact]
    public async Task Submission_missing_a_required_field_is_rejected()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var template = await CreatePublishedAsync(client, adminToken);
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "faculty@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { remarks = "No rating." } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();

        Assert.NotNull(problem);
        Assert.Equal("VALIDATION_FAILED", problem.Code);
        Assert.NotNull(problem.Errors);
        Assert.True(problem.Errors.ContainsKey("performanceRating"));
    }

    [Fact]
    public async Task Draft_template_cannot_be_submitted()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var draft = await TestApi.PostAsync<TemplateDto>(client, adminToken, "/api/forms/templates", CreateBody());
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        Assert.NotNull(draft);

        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/forms/templates/{draft.Id}/submissions",
            new { data = new { performanceRating = 4 } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();

        Assert.NotNull(problem);
        Assert.Equal("FORM_NOT_PUBLISHED", problem.Code);
    }

    [Fact]
    public async Task Faculty_sees_their_own_submissions_and_their_appraisers()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var template = await CreatePublishedAsync(client, adminToken);
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var hodToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "faculty@pms.local");
        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "hod@pms.local");

        using var facultySubmission = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { performanceRating = 4 } });

        Assert.Equal(HttpStatusCode.Created, facultySubmission.StatusCode);

        using var hodSubmission = await TestApi.SendAsync(
            client,
            hodToken,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { performanceRating = 5 } });

        Assert.Equal(HttpStatusCode.Created, hodSubmission.StatusCode);

        var own = await TestApi.GetAsync<List<SubmissionDto>>(client, facultyToken, "/api/forms/submissions");

        Assert.NotNull(own);
        Assert.NotEmpty(own);
        Assert.Contains(own, submission => submission.SubmittedByEmail == "faculty@pms.local");
        Assert.Contains(own, submission => submission.SubmittedByEmail == "hod@pms.local");
        Assert.DoesNotContain(own, submission => submission.SubmittedByEmail == "admin@pms.local");

        var all = await TestApi.GetAsync<List<SubmissionDto>>(client, adminToken, "/api/forms/submissions");

        Assert.NotNull(all);
        Assert.Contains(all, submission => submission.SubmittedByEmail == "hod@pms.local");
        Assert.Contains(all, submission => submission.SubmittedByEmail == "faculty@pms.local");
    }

    [Fact]
    public async Task Invalid_schema_is_rejected_on_create()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/forms/templates",
            CreateBody(schema: """{ "sections": [] }"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDto>();

        Assert.NotNull(problem);
        Assert.Equal("FORM_SCHEMA_INVALID", problem.Code);
        Assert.NotNull(problem.Errors);
        Assert.True(problem.Errors.ContainsKey("schema"));
    }

    [Fact]
    public async Task Drafts_are_hidden_from_non_administrators()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var draft = await TestApi.PostAsync<TemplateDto>(client, adminToken, "/api/forms/templates", CreateBody());
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        Assert.NotNull(draft);

        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Get,
            $"/api/forms/templates/{draft.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var visible = await TestApi.GetAsync<List<TemplateDto>>(client, facultyToken, "/api/forms/templates");

        Assert.NotNull(visible);
        Assert.DoesNotContain(visible, template => template.Id == draft.Id);
    }

    private static object CreateBody(string? key = null, string? schema = null) => new
    {
        key = key ?? $"review-{Guid.CreateVersion7():N}",
        title = "Employee Review",
        description = "Annual review",
        schema = Parse(schema ?? SchemaJson)
    };

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }

    private static async Task<TemplateDto> CreatePublishedAsync(HttpClient client, string token)
    {
        var created = await TestApi.PostAsync<TemplateDto>(client, token, "/api/forms/templates", CreateBody());

        Assert.NotNull(created);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);

        return published;
    }

    private sealed record TemplateDto(
        Guid Id,
        string Key,
        string Title,
        int Version,
        string Status,
        int FieldCount,
        DateTimeOffset? PublishedAt,
        JsonElement Schema);

    private sealed record SubmissionDto(
        Guid Id,
        Guid TemplateId,
        string TemplateKey,
        int TemplateVersion,
        Guid SubmittedByUserId,
        string SubmittedByEmail,
        JsonElement Data);

    private sealed record ProblemDto(string? Code, Dictionary<string, string[]>? Errors);
}
