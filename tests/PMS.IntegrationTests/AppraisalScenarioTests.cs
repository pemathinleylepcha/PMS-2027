using System.Net;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the three appraisal scenarios the flow chart names, including the reviewer step that a
/// disagreement opens. Each scenario uses its own published template because the appraisal store is
/// process-local and shared by the fixture, and the duplicate rule is per person and form.
/// </summary>
public sealed class AppraisalScenarioTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static readonly string[] FacultyRoles = ["Faculty"];
    [Fact]
    public async Task Agreeing_closes_the_faculty_side_and_leaves_the_appraiser_out_of_it()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(client, "faculty18@pms.local", "appraisal-teaching-only");

        Assert.Equal("SubmittedToHod", appraisal.Status);
        Assert.Equal("appraiser9@pms.local", await EmailAsync(client, appraisal.AppraiserUserId));

        var appraiserToken = await TestApi.SignInAsync(factory, client, "appraiser9@pms.local");

        var scored = await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = Answers() });

        Assert.NotNull(scored);
        Assert.Equal("HodAssessmentCompleted", scored.Status);
        Assert.NotNull(scored.AppraiserScore);

        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty18@pms.local");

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
    public async Task Disagreeing_sends_the_appraisal_to_the_reviewer_who_settles_it()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(client, "faculty@pms.local", "appraisal-teaching-only");

        Assert.Equal("hod@pms.local", await EmailAsync(client, appraisal.AppraiserUserId));

        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        await TestApi.PostAsync<AppraisalDto>(
            client,
            appraiserToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = Answers() });

        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var disputed = await TestApi.PostAsync<AppraisalDto>(
            client,
            facultyToken,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Disagree", comment = "The teaching score is too low." });

        Assert.NotNull(disputed);
        Assert.Equal("RejectedByFaculty", disputed.Status);

        // The reviewer named on the appraisal is the Dean, and only that person may settle it.
        Assert.NotNull(disputed.ReviewerUserId);
        Assert.Equal("dean@pms.local", await EmailAsync(client, disputed.ReviewerUserId!.Value));

        using var facultyAttempt = await TestApi.SendAsync(
            client,
            facultyToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/reviewer-decision",
            new { comment = "self-settled" });

        Assert.Equal(HttpStatusCode.Forbidden, facultyAttempt.StatusCode);

        var deanToken = await TestApi.SignInAsync(factory, client, "dean@pms.local");

        var settled = await TestApi.PostAsync<AppraisalDto>(
            client,
            deanToken,
            $"/api/appraisals/{appraisal.Id}/reviewer-decision",
            new { comment = "Score adjusted to the evidence supplied." });

        Assert.NotNull(settled);
        Assert.Equal("ForwardedToHr", settled.Status);
    }

    [Fact]
    public async Task An_appraiser_who_also_self_appraises_keeps_the_two_roles_apart()
    {
        using var client = factory.CreateClient();

        // appraiser50 is both a self-appraiser and the appraiser of faculty100.
        var appraisal = await StartAsync(client, "faculty100@pms.local", "appraisal-teaching-only");

        Assert.Equal("appraiser50@pms.local", await EmailAsync(client, appraisal.AppraiserUserId));

        var dualToken = await TestApi.SignInAsync(factory, client, "appraiser50@pms.local");

        var scored = await TestApi.PostAsync<AppraisalDto>(
            client,
            dualToken,
            $"/api/appraisals/{appraisal.Id}/appraiser-submission",
            new { data = Answers() });

        Assert.NotNull(scored);
        Assert.Equal("HodAssessmentCompleted", scored.Status);

        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty100@pms.local");

        var disputed = await TestApi.PostAsync<AppraisalDto>(
            client,
            facultyToken,
            $"/api/appraisals/{appraisal.Id}/decision",
            new { decision = "Disagree", comment = "Service marks do not match the record." });

        Assert.NotNull(disputed);
        Assert.Equal("RejectedByFaculty", disputed.Status);

        var reviewerToken = await TestApi.SignInAsync(factory, client, "dean@pms.local");

        var settled = await TestApi.PostAsync<AppraisalDto>(
            client,
            reviewerToken,
            $"/api/appraisals/{appraisal.Id}/reviewer-decision",
            new { comment = "Upheld the appraiser." });

        Assert.NotNull(settled);
        Assert.Equal("ForwardedToHr", settled.Status);

        // The same person's own self-appraisal is a separate record and is untouched by the above.
        var ownTemplateId = await TemplateIdAsync(client, "appraisal-hod");
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, ownTemplateId, "appraisal-hod", "appraiser50@pms.local");

        using var ownResponse = await TestApi.SendAsync(
            client,
            dualToken,
            HttpMethod.Post,
            "/api/appraisals",
            new { templateId = ownTemplateId, data = AnswersWithResearch() });

        var ownBody = await ownResponse.Content.ReadAsStringAsync();

        Assert.True(
            ownResponse.IsSuccessStatusCode,
            $"Own appraisal failed: {(int)ownResponse.StatusCode} {ownBody}");

        var own = JsonSerializer.Deserialize<AppraisalDto>(ownBody, WebJson);

        Assert.NotNull(own);
        Assert.NotEqual(appraisal.Id, own.Id);
        Assert.Equal("SubmittedToHod", own.Status);
    }

    [Fact]
    public async Task A_reviewer_cannot_settle_an_appraisal_that_was_never_disputed()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(client, "faculty17@pms.local", "appraisal-teaching-only");

        // faculty17 reports through appraiser9; the Dean is the reviewer for every appraisal.
        var reviewerToken = await TestApi.SignInAsync(factory, client, "dean@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            reviewerToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/reviewer-decision",
            new { comment = "nothing to settle" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_reviewer_who_is_not_named_on_the_appraisal_is_refused()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(
            client,
            "faculty17@pms.local",
            "appraisal-assistant-professor",
            AnswersWithResearch());

        var reviewerToken = await TestApi.SignInAsync(factory, client, "reviewer2@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            reviewerToken,
            HttpMethod.Post,
            $"/api/appraisals/{appraisal.Id}/reviewer-decision",
            new { comment = "not my appraisal" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_dean_is_the_reviewer_for_every_appraisal()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(client, "faculty19@pms.local", "appraisal-teaching-only");

        Assert.NotNull(appraisal.ReviewerUserId);
        Assert.Equal("dean@pms.local", await EmailAsync(client, appraisal.ReviewerUserId!.Value));
    }

    [Fact]
    public async Task A_head_of_department_sees_who_has_submitted_and_who_has_not()
    {
        using var client = factory.CreateClient();

        var appraisal = await StartAsync(client, "faculty49@pms.local", "appraisal-teaching-only");

        var hodToken = await TestApi.SignInAsync(factory, client, "appraiser25@pms.local");

        var team = await TestApi.GetAsync<IReadOnlyList<TeamRowDto>>(
            client,
            hodToken,
            "/api/appraisals/team");

        Assert.NotNull(team);
        Assert.NotEmpty(team);

        var submitted = team.FirstOrDefault(row => row.Email == "faculty49@pms.local");

        Assert.NotNull(submitted);
        Assert.True(submitted.HasSubmitted);
        Assert.Equal(appraisal.Id, submitted.AppraisalId);

        var outstanding = team.FirstOrDefault(row => !row.HasSubmitted);

        Assert.NotNull(outstanding);
        Assert.Null(outstanding.AppraisalId);
    }

    [Fact]
    public async Task A_faculty_member_without_a_head_of_department_is_appraised_by_the_dean()
    {
        using var client = factory.CreateClient();

        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, "appraisal-teaching-only");

        // Clear the appraiser so the fallback is what resolves B.
        var facultyId = await UserIdAsync(client, adminToken, "faculty21@pms.local");

        using var cleared = await TestApi.SendAsync(
            client,
            adminToken,
            HttpMethod.Put,
            $"/api/users/{facultyId}",
            new
            {
                firstName = "Faculty",
                middleName = "Twentyone",
                lastName = "Member",
                employeeNumber = "SMU-FA021",
                department = "Computer Science",
                designation = "Assistant Professor",
                phone = "+91 90000 00021",
                reportsToUserId = (Guid?)null,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = "appraisal-teaching-only",
                assignedFormTemplateId = templateId,
                roles = FacultyRoles,
                isActive = true
            });

        Assert.True(cleared.IsSuccessStatusCode, await cleared.Content.ReadAsStringAsync());

        await TestApi.AssignFormAsync(client, adminToken, templateId, "appraisal-teaching-only", "faculty21@pms.local");

        var token = await TestApi.SignInAsync(factory, client, "faculty21@pms.local");

        var created = await TestApi.PostAsync<AppraisalDto>(
            client,
            token,
            "/api/appraisals",
            new { templateId, data = Answers() });

        Assert.NotNull(created);
        Assert.Equal("dean@pms.local", await EmailAsync(client, created.AppraiserUserId));
    }

    private async Task<AppraisalDto> StartAsync(
        HttpClient client,
        string email,
        string templateKey,
        Dictionary<string, object>? answers = null)
    {
        var templateId = await TemplateIdAsync(client, templateKey);
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, templateId, templateKey, email);

        var token = await TestApi.SignInAsync(factory, client, email);

        var created = await TestApi.PostAsync<AppraisalDto>(
            client,
            token,
            "/api/appraisals",
            new { templateId, data = answers ?? Answers() });

        Assert.NotNull(created);

        return created;
    }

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

    private async Task<string> EmailAsync(HttpClient client, Guid userId)
    {
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, adminToken, "/api/users");

        Assert.NotNull(users);

        var user = users.FirstOrDefault(item => item.Id == userId);

        Assert.NotNull(user);

        return user.Email;
    }

    private static Dictionary<string, object> Answers() => new(StringComparer.Ordinal)
    {
        ["teachingDelivery"] = 18,
        ["teachingMaterial"] = 9,
        ["serviceDuties"] = 13,
        ["developmentActivity"] = 17,
        ["mentoringSupport"] = 9
    };

    private static async Task<Guid> UserIdAsync(HttpClient client, string adminToken, string email)
    {
        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, adminToken, "/api/users");

        Assert.NotNull(users);

        var user = users.FirstOrDefault(item => item.Email == email);

        Assert.NotNull(user);

        return user.Id;
    }

    private static Dictionary<string, object> AnswersWithResearch() => new(StringComparer.Ordinal)
    {
        ["teachingDelivery"] = 18,
        ["teachingMaterial"] = 9,
        ["researchOutput"] = 20,
        ["researchQuality"] = 12,
        ["serviceDuties"] = 13,
        ["developmentActivity"] = 17,
        ["mentoringSupport"] = 9
    };

    private sealed record TemplateDto(Guid Id, string Key, string Title);

    private sealed record UserDto(Guid Id, string Email, string FullName);

    private sealed record TeamRowDto(
        Guid UserId,
        string Email,
        string FullName,
        bool HasSubmitted,
        Guid? AppraisalId,
        string? Status,
        decimal? SelfScore);

    private sealed record AppraisalDto(
        Guid Id,
        Guid FacultyUserId,
        string FacultyEmail,
        Guid AppraiserUserId,
        Guid? ReviewerUserId,
        string Status,
        decimal SelfScore,
        decimal? AppraiserScore,
        string? Decision);
}
