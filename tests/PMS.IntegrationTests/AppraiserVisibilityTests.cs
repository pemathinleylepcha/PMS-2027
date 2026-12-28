using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers what an appraiser can see. A self-appraisal submitted from the plain form page has to reach
/// the appraiser assigned to that person, and nobody outside their branch.
/// </summary>
public sealed class AppraiserVisibilityTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "id": "teaching",
              "title": "Teaching",
              "weightage": 100,
              "fields": [
                { "name": "delivery", "type": "number", "label": "Delivery", "required": true, "maxMarks": 50 },
                { "name": "remarks", "type": "textarea", "label": "Remarks" }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task An_appraiser_sees_the_self_appraisal_of_their_subordinate()
    {
        using var client = factory.CreateClient();
        var template = await CreatePublishedAsync(client);
        var faculty = await TestApi.SignInAsync(factory, client, "faculty9@pms.local");
        var admin = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, admin, template.Id, template.Key, "faculty9@pms.local");
        var appraiser = await TestApi.SignInAsync(factory, client, "appraiser5@pms.local");

        var submission = await TestApi.PostAsync<SubmissionDto>(
            client,
            faculty,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { delivery = 40, remarks = "solid" } });

        Assert.NotNull(submission);

        var visible = await TestApi.GetAsync<List<SubmissionDto>>(client, appraiser, "/api/forms/submissions");

        Assert.NotNull(visible);
        Assert.Contains(visible, item => item.Id == submission.Id);

        var detail = await TestApi.GetAsync<SubmissionDto>(
            client,
            appraiser,
            $"/api/forms/submissions/{submission.Id}");

        Assert.NotNull(detail);
        Assert.Equal("faculty9@pms.local", detail.SubmittedByEmail);
    }

    [Fact]
    public async Task A_plain_submission_creates_the_appraisal_for_the_appraiser()
    {
        using var client = factory.CreateClient();
        var template = await CreatePublishedAsync(client);
        var faculty = await TestApi.SignInAsync(factory, client, "faculty9@pms.local");
        var admin = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, admin, template.Id, template.Key, "faculty9@pms.local");
        var appraiser = await TestApi.SignInAsync(factory, client, "appraiser5@pms.local");

        var submission = await TestApi.PostAsync<SubmissionDto>(
            client,
            faculty,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { delivery = 40, remarks = "solid" } });

        Assert.NotNull(submission);

        var appraisals = await TestApi.GetAsync<List<AppraisalDto>>(client, appraiser, "/api/appraisals");

        Assert.NotNull(appraisals);

        var created = appraisals.FirstOrDefault(item => item.TemplateKey == template.Key);

        Assert.NotNull(created);
        Assert.Equal("faculty9@pms.local", created.FacultyEmail);
        Assert.Equal("SubmittedToHod", created.Status);
        Assert.Equal(80m, created.SelfScore);
    }

    [Fact]
    public async Task A_colleague_outside_the_branch_sees_neither_the_submission_nor_the_appraisal()
    {
        using var client = factory.CreateClient();
        var template = await CreatePublishedAsync(client);
        var faculty = await TestApi.SignInAsync(factory, client, "faculty9@pms.local");
        var admin = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, admin, template.Id, template.Key, "faculty9@pms.local");
        var outsider = await TestApi.SignInAsync(factory, client, "faculty1@pms.local");

        var submission = await TestApi.PostAsync<SubmissionDto>(
            client,
            faculty,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { delivery = 40, remarks = "solid" } });

        Assert.NotNull(submission);

        using var detail = await TestApi.SendAsync(
            client,
            outsider,
            HttpMethod.Get,
            $"/api/forms/submissions/{submission.Id}");

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        var visible = await TestApi.GetAsync<List<SubmissionDto>>(client, outsider, "/api/forms/submissions");

        Assert.NotNull(visible);
        Assert.DoesNotContain(visible, item => item.Id == submission.Id);

        var appraisals = await TestApi.GetAsync<List<AppraisalDto>>(client, outsider, "/api/appraisals");

        Assert.NotNull(appraisals);
        Assert.DoesNotContain(appraisals, item => item.TemplateKey == template.Key);
    }

    [Fact]
    public async Task The_appraiser_can_score_the_appraisal_that_appeared()
    {
        using var client = factory.CreateClient();
        var template = await CreatePublishedAsync(client);
        var faculty = await TestApi.SignInAsync(factory, client, "faculty9@pms.local");
        var admin = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, admin, template.Id, template.Key, "faculty9@pms.local");
        var appraiser = await TestApi.SignInAsync(factory, client, "appraiser5@pms.local");

        var submission = await TestApi.PostAsync<SubmissionDto>(
            client,
            faculty,
            $"/api/forms/templates/{template.Id}/submissions",
            new { data = new { delivery = 40, remarks = "solid" } });

        Assert.NotNull(submission);

        var appraisals = await TestApi.GetAsync<List<AppraisalDto>>(client, appraiser, "/api/appraisals");

        Assert.NotNull(appraisals);

        var created = appraisals.First(item => item.TemplateKey == template.Key);

        var scored = await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiser,
            $"/api/appraisals/{created.Id}/appraiser-submission",
            new { data = new { delivery = 35, remarks = "agreed" } });

        Assert.NotNull(scored);
        Assert.Equal("HodAssessmentCompleted", scored.Status);
        Assert.Equal(70m, scored.AppraiserScore);
    }

    private async Task<TemplateDto> CreatePublishedAsync(HttpClient client)
    {
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            "/api/forms/templates",
            new
            {
                key = $"visibility-{Guid.CreateVersion7():N}",
                title = "Visibility Check",
                description = "Appraiser visibility",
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

    private static JsonElement Parse() => JsonElement.Parse(SchemaJson);

    private sealed record TemplateDto(Guid Id, string Key, string Title, string Status);

    private sealed record SubmissionDto(
        Guid Id,
        Guid TemplateId,
        string TemplateKey,
        string SubmittedByEmail,
        JsonElement Data);

    private sealed record AppraisalDto(
        Guid Id,
        string FacultyEmail,
        string TemplateKey,
        string Status,
        decimal SelfScore,
        decimal? AppraiserScore);
}
