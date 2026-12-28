using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the appraisal cycle: A is submitted by the faculty member, B by the assigned appraiser, and
/// the faculty member then agrees or disagrees with B. Also covers who may see and who may act.
/// </summary>
/// <remarks>
/// The appraisal store is process-local and shared by the whole fixture, so each test uses its own
/// published template. The duplicate-appraisal rule is per faculty member and form, and reusing one
/// form across tests would make every test after the first collide with an appraisal still open.
/// </remarks>
public sealed class AppraisalTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private static readonly string[] FacultyRoles = ["Faculty"];

    [Fact]
    public async Task Appraisals_reject_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/appraisals", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_faculty_member_starts_an_appraisal_with_the_directory_appraiser()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var templateId = await TemplateIdAsync(client, "appraisal-teaching-only");
        var appraiserId = await UserIdAsync(client, token, "hod@pms.local");

        var created = await TestApi.PostAsync<AppraisalDto>(
            client,
            token,
            "/api/appraisals",
            new { templateId, data = SelfAnswersWithoutResearch() });

        Assert.NotNull(created);
        Assert.Equal("SubmittedToHod", created.Status);
        Assert.Equal(appraiserId, created.AppraiserUserId);
        Assert.True(created.SelfScore > 0m);
        Assert.Null(created.AppraiserScore);
        Assert.Null(created.Decision);
    }

    [Fact]
    public async Task The_appraiser_scores_b_and_the_faculty_member_agrees()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-assistant-professor");

        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        var assessed = await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        Assert.NotNull(assessed);
        Assert.Equal("HodAssessmentCompleted", assessed.Status);
        Assert.NotNull(assessed.AppraiserScore);
        Assert.Equal(JsonValueKind.Object, assessed.AppraiserData?.ValueKind);

        var decided = await TestApi.PostAsync<AppraisalDto>(
            client,
            facultyToken,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Agree", comment = (string?)null });

        Assert.NotNull(decided);
        Assert.Equal("AcceptedByFaculty", decided.Status);
        Assert.Equal("Agree", decided.Decision);
    }

    [Fact]
    public async Task A_disagreement_needs_a_reason_and_then_reaches_the_dean()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-associate-professor");
        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        using var refused = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Disagree", comment = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        var decided = await TestApi.PostAsync<AppraisalDto>(
            client,
            facultyToken,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Disagree", comment = "The teaching score is too low." });

        Assert.NotNull(decided);
        Assert.Equal("RejectedByFaculty", decided.Status);
        Assert.Equal("Disagree", decided.Decision);
        Assert.Equal("The teaching score is too low.", decided.DecisionComment);
    }

    [Fact]
    public async Task Only_the_assigned_appraiser_may_submit_b()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-professor");

        // The faculty member is not the appraiser, so the assessment is refused.
        using var response = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Only_the_faculty_member_may_decide()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-research-intensive");
        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        using var response = await TestApi.SendAsync(
            client,
            appraiserToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Agree", comment = (string?)null });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_second_assessment_is_refused_once_b_is_recorded()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-lab-instructor");
        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        using var second = await TestApi.SendAsync(
            client,
            appraiserToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = AppraiserAnswers() });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task An_open_appraisal_for_the_same_form_cannot_be_started_twice()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var templateId = await TemplateIdAsync(client, "appraisal-probationer");

        await TestApi.PostAsync<AppraisalDto>(
            client,
            token,
            "/api/appraisals",
            new { templateId, data = SelfAnswers() });

        using var second = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/appraisals",
            new { templateId, data = SelfAnswers() });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task The_appraiser_sees_the_assigned_appraisal_and_an_outsider_does_not()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-visiting-faculty");

        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        var assigned = await TestApi.GetAsync<IReadOnlyList<AppraisalDto>>(client, appraiserToken, "/api/appraisals");

        Assert.NotNull(assigned);
        Assert.Contains(assigned, item => item.Id == appraisal.Id);

        var detail = await TestApi.GetAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}");

        Assert.NotNull(detail);
        Assert.Equal(JsonValueKind.Object, detail.SelfData.ValueKind);

        // A different faculty member is neither owner, appraiser nor reviewer.
        var outsiderToken = await TestApi.SignInAsync(factory, client, "faculty2@pms.local");

        using var hidden = await TestApi.SendAsync(
            client,
            outsiderToken,
            HttpMethod.Get,
            $"/api/appraisals/{appraisal.Id}");

        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task Hr_sees_every_appraisal()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var appraisal = await StartAsync(client, facultyToken, "appraisal-hod");

        var hrToken = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var all = await TestApi.GetAsync<IReadOnlyList<AppraisalDto>>(client, hrToken, "/api/appraisals");

        Assert.NotNull(all);
        Assert.Contains(all, item => item.Id == appraisal.Id);
    }

    [Fact]
    public async Task A_person_without_an_appraiser_is_appraised_by_the_dean()
    {
        using var client = factory.CreateClient();
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var email = $"noappraiser-{Guid.CreateVersion7():N}@pms.local";

        var created = await TestApi.PostAsync<UserDto>(
            client,
            adminToken,
            "/api/users",
            new
            {
                email,
                firstName = "No",
                middleName = "",
                lastName = "Appraiser",
                employeeNumber = $"SMU-{Guid.CreateVersion7():N}"[..16],
                department = "Computer Science",
                designation = "Lecturer",
                phone = "+91 90000 00000",
                photoPath = (string?)null,
                reportsToUserId = (Guid?)null,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = "appraisal-dean",
                markingDataPath = (string?)null,
                isActive = true,
                roles = FacultyRoles
            });

        Assert.NotNull(created);

        var token = await TestApi.SignInAsync(factory, client, email);
        var templateId = await TemplateIdAsync(client, "appraisal-dean");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/appraisals",
            new { templateId, data = SelfAnswers() });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"status\":\"SubmittedToHod\"", body, StringComparison.Ordinal);

        // With nobody named on the profile, the Dean is the appraiser of record.
        var deanId = await UserIdAsync(client, adminToken, "dean@pms.local");

        Assert.Contains($"\"appraiserUserId\":\"{deanId}\"", body, StringComparison.Ordinal);
    }

    private async Task<AppraisalDto> StartAsync(HttpClient client, string token, string templateKey)
    {
        var templateId = await TemplateIdAsync(client, templateKey);

        var created = await TestApi.PostAsync<AppraisalDto>(
            client,
            token,
            "/api/appraisals",
            new { templateId, data = SelfAnswers() });

        Assert.NotNull(created);

        return created;
    }

    /// <summary>
    /// The catalogue is filtered to the caller's assigned form, so it is read as an administrator to
    /// find a template by key.
    /// </summary>
    private async Task<Guid> TemplateIdAsync(HttpClient client, string templateKey)
    {
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            adminToken,
            "/api/forms/templates");

        Assert.NotNull(templates);

        var template = templates.FirstOrDefault(item => item.Key == templateKey);

        Assert.NotNull(template);

        return template.Id;
    }

    private static async Task<Guid> UserIdAsync(HttpClient client, string token, string email)
    {
        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var user = users.FirstOrDefault(item => item.Email == email);

        Assert.NotNull(user);

        return user.Id;
    }

    private static Dictionary<string, object> SelfAnswers() => new(StringComparer.Ordinal)
    {
        ["teachingDelivery"] = 18,
        ["teachingMaterial"] = 9,
        ["researchOutput"] = 20,
        ["researchQuality"] = 12,
        ["serviceDuties"] = 13,
        ["developmentActivity"] = 17,
        ["mentoringSupport"] = 9
    };

    private static Dictionary<string, object> SelfAnswersWithoutResearch() => new(StringComparer.Ordinal)
    {
        ["teachingDelivery"] = 18,
        ["teachingMaterial"] = 9,
        ["serviceDuties"] = 13,
        ["developmentActivity"] = 17,
        ["mentoringSupport"] = 9
    };

    private static Dictionary<string, object> AppraiserAnswers() => new(StringComparer.Ordinal)
    {
        ["teachingDelivery"] = 15,
        ["teachingMaterial"] = 8,
        ["researchOutput"] = 18,
        ["researchQuality"] = 10,
        ["serviceDuties"] = 12,
        ["developmentActivity"] = 16,
        ["mentoringSupport"] = 8
    };

    private sealed record TemplateDto(Guid Id, string Key, string Title);

    private sealed record UserDto(Guid Id, string Email, string FullName);

    private sealed record AppraisalDto(
        Guid Id,
        Guid FacultyUserId,
        string FacultyEmail,
        Guid AppraiserUserId,
        Guid? ReviewerUserId,
        Guid TemplateId,
        string TemplateKey,
        int TemplateVersion,
        Guid SelfSubmissionId,
        Guid? AppraiserSubmissionId,
        string Status,
        decimal SelfScore,
        decimal? AppraiserScore,
        string? Decision,
        string? DecisionComment,
        DateTimeOffset? DecidedAt,
        JsonElement SelfData,
        JsonElement? AppraiserData,
        DateTimeOffset CreatedAt,
        DateTimeOffset? ModifiedAt);
}
