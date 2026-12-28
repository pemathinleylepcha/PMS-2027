using System.Net;
using System.Net.Http.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers bulk form assignment and the initials the directory derives for an avatar. Assignment is the
/// only way to put a form on thousands of profiles without editing each one.
/// </summary>
public sealed class UserFormAssignmentTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Assignment_requires_the_administrator_role()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users/assign-form",
            new { formKey = "appraisal-teaching-only", role = "Faculty" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assignment_needs_a_form()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users/assign-form",
            new { role = "Faculty" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Assignment_by_role_sets_both_the_key_and_the_template_id()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "appraisal-probationer");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { templateId, formKey = "appraisal-probationer", role = "Reviewer" });

        Assert.NotNull(result);
        Assert.True(result.Matched > 0);
        Assert.True(result.Assigned > 0);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var reviewers = users.Where(user => user.Roles.Contains("Reviewer")).ToArray();

        Assert.NotEmpty(reviewers);
        Assert.All(reviewers, user =>
        {
            Assert.Equal("appraisal-probationer", user.AssignedFormKey);
            Assert.Equal(templateId, user.AssignedFormTemplateId);
        });
    }

    [Fact]
    public async Task A_second_identical_assignment_changes_nothing()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "appraisal-dean");

        var body = new { templateId, formKey = "appraisal-dean", role = "Dean" };

        var first = await TestApi.PostAsync<AssignDto>(client, token, "/api/users/assign-form", body);

        Assert.NotNull(first);
        Assert.True(first.Assigned > 0);

        var second = await TestApi.PostAsync<AssignDto>(client, token, "/api/users/assign-form", body);

        Assert.NotNull(second);
        Assert.Equal(0, second.Assigned);
        Assert.Equal(first.Matched, second.Unchanged);
    }

    [Fact]
    public async Task Assignment_can_target_explicit_ids()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "appraisal-hod");

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var target = users.First(user => user.Email == "faculty@pms.local");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { templateId, formKey = "appraisal-hod", userIds = new[] { target.Id } });

        Assert.NotNull(result);
        Assert.Equal(1, result.Matched);
        Assert.Equal(1, result.Assigned);

        var updated = await TestApi.GetAsync<UserDto>(client, token, $"/api/users/{target.Id}");

        Assert.NotNull(updated);
        Assert.Equal(templateId, updated.AssignedFormTemplateId);
    }

    [Fact]
    public async Task A_filter_that_matches_nobody_reports_zero()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { formKey = "appraisal-teaching-only", department = "No Such Department" });

        Assert.NotNull(result);
        Assert.Equal(0, result.Matched);
        Assert.Equal(0, result.Assigned);
    }

    [Fact]
    public async Task The_directory_derives_initials_from_the_name()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var faculty = users.First(user => user.Email == "faculty@pms.local");

        // Pema T Lepcha -> PL
        Assert.Equal("PL", faculty.Initials);

        var vc = users.First(user => user.Email == "vc@pms.local");

        Assert.False(string.IsNullOrWhiteSpace(vc.Initials));
        Assert.True(vc.Initials.Length <= 2);
    }

    private static async Task<Guid> TemplateIdAsync(HttpClient client, string token, string key)
    {
        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            token,
            "/api/forms/templates");

        Assert.NotNull(templates);

        var template = templates.FirstOrDefault(item => item.Key == key);

        Assert.NotNull(template);

        return template.Id;
    }

    private sealed record TemplateDto(Guid Id, string Key, string Title);

    private sealed record AssignDto(int Assigned, int Unchanged, int Matched);

    private sealed record UserDto(
        Guid Id,
        string Email,
        string FullName,
        string Initials,
        string? AssignedFormKey,
        Guid? AssignedFormTemplateId,
        IReadOnlyList<string> Roles);
}
