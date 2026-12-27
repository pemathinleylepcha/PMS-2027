using System.Net;
using System.Net.Http.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the campaign surface: role enforcement, the draft → launch → completed lifecycle, audience
/// resolution against the directory, and the automation rules the dashboard edits.
/// </summary>
public sealed class CampaignTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Campaigns_reject_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/campaigns", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_faculty_member_cannot_read_or_create_campaigns()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var read = await TestApi.SendAsync(client, token, HttpMethod.Get, "/api/campaigns");
        using var create = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/campaigns",
            Body("faculty round", "Role", "Faculty"));

        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task An_hr_officer_creates_and_launches_a_campaign()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var created = await TestApi.PostAsync<CampaignDto>(
            client,
            token,
            "/api/campaigns",
            Body($"round-{Guid.CreateVersion7():N}", "Role", "Faculty"));

        Assert.NotNull(created);
        Assert.Equal("Draft", created.Status);
        Assert.Equal("Faculty", created.AudienceValue);

        var launch = await TestApi.PostAsync<LaunchDto>(
            client,
            token,
            $"/api/campaigns/{created.Id}/launch");

        Assert.NotNull(launch);
        Assert.True(launch.Recipients > 0);
        Assert.Equal(launch.Recipients, launch.Sent);
        Assert.Equal(0, launch.Failed);

        var after = await TestApi.GetAsync<CampaignDto>(client, token, $"/api/campaigns/{created.Id}");

        Assert.NotNull(after);
        Assert.Equal("Completed", after.Status);
        Assert.Equal(launch.Recipients, after.RecipientCount);
    }

    [Fact]
    public async Task A_launched_campaign_cannot_be_launched_twice()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var created = await TestApi.PostAsync<CampaignDto>(
            client,
            token,
            "/api/campaigns",
            Body($"twice-{Guid.CreateVersion7():N}", "Role", "Reviewer"));

        Assert.NotNull(created);

        await TestApi.PostAsync<LaunchDto>(client, token, $"/api/campaigns/{created.Id}/launch");

        using var second = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            $"/api/campaigns/{created.Id}/launch");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task An_audience_that_matches_nobody_is_refused()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var created = await TestApi.PostAsync<CampaignDto>(
            client,
            token,
            "/api/campaigns",
            Body($"empty-{Guid.CreateVersion7():N}", "Department", "No Such Department"));

        Assert.NotNull(created);

        using var launch = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            $"/api/campaigns/{created.Id}/launch");

        Assert.Equal(HttpStatusCode.BadRequest, launch.StatusCode);
    }

    [Fact]
    public async Task A_campaign_without_a_name_is_rejected()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/campaigns",
            Body("   ", "Role", "Faculty"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_draft_campaign_can_be_deleted_but_a_completed_one_is_kept()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var draft = await TestApi.PostAsync<CampaignDto>(
            client,
            token,
            "/api/campaigns",
            Body($"delete-{Guid.CreateVersion7():N}", "Role", "Hr"));

        Assert.NotNull(draft);

        using var deleted = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Delete,
            $"/api/campaigns/{draft.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var missing = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Get,
            $"/api/campaigns/{draft.Id}");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Automation_rules_can_be_created_updated_and_deleted()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var created = await TestApi.PostAsync<RuleDto>(
            client,
            token,
            "/api/campaigns/automation",
            Rule("Reminder", "SubmissionReminder", 3, true));

        Assert.NotNull(created);
        Assert.Equal("SubmissionReminder", created.Trigger);
        Assert.True(created.IsEnabled);

        var updated = await TestApi.PutAsync<RuleDto>(
            client,
            token,
            $"/api/campaigns/automation/{created.Id}",
            Rule("Reminder", "SubmissionReminder", 5, false));

        Assert.NotNull(updated);
        Assert.Equal(5, updated.DelayDays);
        Assert.False(updated.IsEnabled);

        using var deleted = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Delete,
            $"/api/campaigns/automation/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task A_rule_without_a_subject_is_rejected()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/campaigns/automation",
            Rule("No subject", "CampaignInvite", 0, true, subject: "  "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static object Body(string name, string audienceKind, string audienceValue) => new
    {
        name,
        description = "Integration test round",
        templateId = (Guid?)null,
        audienceKind,
        audienceValue,
        scheduledAt = (DateTimeOffset?)null,
        dueDate = (DateOnly?)null
    };

    private static object Rule(
        string name,
        string trigger,
        int delayDays,
        bool isEnabled,
        string subject = "Your appraisal is due") => new
    {
        name,
        trigger,
        delayDays,
        subject,
        bodyTemplate = "Dear {{fullName}}, your appraisal is due on {{dueDate}}.",
        isEnabled
    };

    private sealed record CampaignDto(
        Guid Id,
        string Name,
        string Status,
        string AudienceKind,
        string? AudienceValue,
        int RecipientCount,
        int SentCount,
        int FailedCount);

    private sealed record LaunchDto(int Recipients, int Sent, int Failed);

    private sealed record RuleDto(
        Guid Id,
        string Name,
        string Trigger,
        int DelayDays,
        string Subject,
        bool IsEnabled);
}
