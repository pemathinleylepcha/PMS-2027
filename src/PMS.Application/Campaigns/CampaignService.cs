using System.Globalization;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity;
using PMS.Domain.Campaigns;
using PMS.Domain.Identity;

namespace PMS.Application.Campaigns;

/// <summary>Campaign and email-automation operations behind the administration dashboard.</summary>
public interface ICampaignService
{
    Task<IReadOnlyList<CampaignView>> ListCampaignsAsync(CancellationToken cancellationToken);

    Task<CampaignResult<CampaignView>> GetCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task<CampaignResult<CampaignView>> CreateCampaignAsync(CampaignDraft draft, CancellationToken cancellationToken);

    Task<CampaignResult<CampaignView>> UpdateCampaignAsync(
        Guid id,
        CampaignDraft draft,
        CancellationToken cancellationToken);

    Task<CampaignResult<CampaignDeleted>> DeleteCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task<CampaignResult<CampaignLaunch>> LaunchCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task<CampaignResult<CampaignView>> CancelCampaignAsync(
        Guid id,
        string? reason,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<EmailRuleView>> ListRulesAsync(CancellationToken cancellationToken);

    Task<CampaignResult<EmailRuleView>> CreateRuleAsync(EmailRuleDraft draft, CancellationToken cancellationToken);

    Task<CampaignResult<EmailRuleView>> UpdateRuleAsync(
        Guid id,
        EmailRuleDraft draft,
        CancellationToken cancellationToken);

    Task<CampaignResult<CampaignDeleted>> DeleteRuleAsync(Guid id, CancellationToken cancellationToken);

    Task<CampaignStats> StatsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Resolves a campaign audience against the live directory, sends the invitations and records the
/// outcome. Sending is best effort per recipient: one bad address does not stop the round, it is counted
/// as a failure so the dashboard can show it.
/// </summary>
public sealed class CampaignService(
    ICampaignStore store,
    IUserDirectory directory,
    IEmailSender emailSender,
    TimeProvider clock) : ICampaignService
{
    public async Task<IReadOnlyList<CampaignView>> ListCampaignsAsync(CancellationToken cancellationToken)
    {
        var campaigns = await store.ListCampaignsAsync(cancellationToken).ConfigureAwait(false);

        return [.. campaigns.Select(ToView)];
    }

    public async Task<CampaignResult<CampaignView>> GetCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        var campaign = await store.FindCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        return campaign is null
            ? NotFound()
            : new CampaignResult<CampaignView>(ToView(campaign));
    }

    public async Task<CampaignResult<CampaignView>> CreateCampaignAsync(
        CampaignDraft draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (Validate(draft) is { } errors)
        {
            return Invalid(errors);
        }

        var campaign = new Campaign
        {
            CreatedAt = clock.GetUtcNow()
        };

        Apply(campaign, draft);

        await store.AddCampaignAsync(campaign, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<CampaignView>(ToView(campaign));
    }

    public async Task<CampaignResult<CampaignView>> UpdateCampaignAsync(
        Guid id,
        CampaignDraft draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var campaign = await store.FindCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        if (campaign is null)
        {
            return NotFound();
        }

        if (campaign.Status is CampaignStatus.Running or CampaignStatus.Completed)
        {
            return new CampaignResult<CampaignView>(
                CampaignFailureReason.Conflict,
                "A campaign that has already run cannot be edited. Create a new round instead.");
        }

        if (Validate(draft) is { } errors)
        {
            return Invalid(errors);
        }

        Apply(campaign, draft);
        campaign.ModifiedAt = clock.GetUtcNow();

        await store.UpdateCampaignAsync(campaign, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<CampaignView>(ToView(campaign));
    }

    public async Task<CampaignResult<CampaignDeleted>> DeleteCampaignAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var campaign = await store.FindCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        if (campaign is null)
        {
            return new CampaignResult<CampaignDeleted>(CampaignFailureReason.NotFound, "Campaign not found.");
        }

        if (campaign.Status == CampaignStatus.Running)
        {
            return new CampaignResult<CampaignDeleted>(
                CampaignFailureReason.Conflict,
                "A running campaign cannot be deleted. Cancel it first.");
        }

        var removed = await store.RemoveCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<CampaignDeleted>(new CampaignDeleted(removed));
    }

    public async Task<CampaignResult<CampaignLaunch>> LaunchCampaignAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var campaign = await store.FindCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        if (campaign is null)
        {
            return new CampaignResult<CampaignLaunch>(CampaignFailureReason.NotFound, "Campaign not found.");
        }

        if (campaign.Status is CampaignStatus.Running or CampaignStatus.Completed)
        {
            return new CampaignResult<CampaignLaunch>(
                CampaignFailureReason.Conflict,
                "This campaign has already been launched.");
        }

        if (campaign.Status == CampaignStatus.Cancelled)
        {
            return new CampaignResult<CampaignLaunch>(
                CampaignFailureReason.Conflict,
                "A cancelled campaign cannot be launched.");
        }

        var recipients = await ResolveAudienceAsync(campaign, cancellationToken).ConfigureAwait(false);

        if (recipients.Count == 0)
        {
            return new CampaignResult<CampaignLaunch>(
                CampaignFailureReason.Invalid,
                "The chosen audience matches nobody in the directory.");
        }

        campaign.Status = CampaignStatus.Running;
        campaign.RecipientCount = recipients.Count;
        campaign.LastRunAt = clock.GetUtcNow();

        await store.UpdateCampaignAsync(campaign, cancellationToken).ConfigureAwait(false);

        var sent = 0;
        var failed = 0;

        foreach (var recipient in recipients)
        {
            try
            {
                await emailSender
                    .SendAsync(BuildInvitation(campaign, recipient), cancellationToken)
                    .ConfigureAwait(false);

                sent++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
            }
        }

        campaign.SentCount = sent;
        campaign.FailedCount = failed;
        campaign.Status = CampaignStatus.Completed;
        campaign.ModifiedAt = clock.GetUtcNow();

        await store.UpdateCampaignAsync(campaign, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<CampaignLaunch>(new CampaignLaunch(recipients.Count, sent, failed));
    }

    public async Task<CampaignResult<CampaignView>> CancelCampaignAsync(
        Guid id,
        string? reason,
        CancellationToken cancellationToken)
    {
        var campaign = await store.FindCampaignAsync(id, cancellationToken).ConfigureAwait(false);

        if (campaign is null)
        {
            return NotFound();
        }

        if (campaign.Status is CampaignStatus.Completed or CampaignStatus.Cancelled)
        {
            return new CampaignResult<CampaignView>(
                CampaignFailureReason.Conflict,
                "Only a draft, scheduled or running campaign can be cancelled.");
        }

        campaign.Status = CampaignStatus.Cancelled;
        campaign.CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        campaign.ModifiedAt = clock.GetUtcNow();

        await store.UpdateCampaignAsync(campaign, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<CampaignView>(ToView(campaign));
    }

    public async Task<IReadOnlyList<EmailRuleView>> ListRulesAsync(CancellationToken cancellationToken)
    {
        var rules = await store.ListRulesAsync(cancellationToken).ConfigureAwait(false);

        return [.. rules.Select(ToView)];
    }

    public async Task<CampaignResult<EmailRuleView>> CreateRuleAsync(
        EmailRuleDraft draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        if (Validate(draft) is { } errors)
        {
            return new CampaignResult<EmailRuleView>(CampaignFailureReason.Invalid, "The rule is not valid.", errors);
        }

        var rule = new EmailAutomationRule
        {
            CreatedAt = clock.GetUtcNow()
        };

        Apply(rule, draft);

        await store.AddRuleAsync(rule, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<EmailRuleView>(ToView(rule));
    }

    public async Task<CampaignResult<EmailRuleView>> UpdateRuleAsync(
        Guid id,
        EmailRuleDraft draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var rule = await store.FindRuleAsync(id, cancellationToken).ConfigureAwait(false);

        if (rule is null)
        {
            return new CampaignResult<EmailRuleView>(CampaignFailureReason.NotFound, "Automation rule not found.");
        }

        if (Validate(draft) is { } errors)
        {
            return new CampaignResult<EmailRuleView>(CampaignFailureReason.Invalid, "The rule is not valid.", errors);
        }

        Apply(rule, draft);
        rule.ModifiedAt = clock.GetUtcNow();

        await store.UpdateRuleAsync(rule, cancellationToken).ConfigureAwait(false);

        return new CampaignResult<EmailRuleView>(ToView(rule));
    }

    public async Task<CampaignResult<CampaignDeleted>> DeleteRuleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var removed = await store.RemoveRuleAsync(id, cancellationToken).ConfigureAwait(false);

        return removed
            ? new CampaignResult<CampaignDeleted>(new CampaignDeleted(true))
            : new CampaignResult<CampaignDeleted>(CampaignFailureReason.NotFound, "Automation rule not found.");
    }

    public async Task<CampaignStats> StatsAsync(CancellationToken cancellationToken)
    {
        var campaigns = await store.ListCampaignsAsync(cancellationToken).ConfigureAwait(false);
        var rules = await store.ListRulesAsync(cancellationToken).ConfigureAwait(false);

        return new CampaignStats(
            campaigns.Count,
            campaigns.Count(campaign => campaign.Status == CampaignStatus.Draft),
            campaigns.Count(campaign => campaign.Status == CampaignStatus.Scheduled),
            campaigns.Count(campaign => campaign.Status == CampaignStatus.Running),
            campaigns.Count(campaign => campaign.Status == CampaignStatus.Completed),
            campaigns.Count(campaign => campaign.Status == CampaignStatus.Cancelled),
            campaigns.Sum(campaign => campaign.SentCount),
            rules.Count,
            rules.Count(rule => rule.IsEnabled));
    }

    /// <summary>
    /// Turns the audience selector into a recipient list. Inactive people are always excluded, and the
    /// sender's own address is never included twice.
    /// </summary>
    private async Task<IReadOnlyList<UserProfile>> ResolveAudienceAsync(
        Campaign campaign,
        CancellationToken cancellationToken)
    {
        var all = await directory.ListAsync(cancellationToken).ConfigureAwait(false);

        IEnumerable<UserProfile> selected = campaign.AudienceKind switch
        {
            CampaignAudienceKind.Role => all.Where(user =>
                user.Roles.Contains(campaign.AudienceValue ?? string.Empty, StringComparer.Ordinal)),
            CampaignAudienceKind.Department => all.Where(user =>
                string.Equals(user.Department, campaign.AudienceValue, StringComparison.OrdinalIgnoreCase)),
            CampaignAudienceKind.SubtreeOf => await ResolveSubtreeAsync(campaign, cancellationToken)
                .ConfigureAwait(false),
            _ => all
        };

        return
        [
            .. selected
                .Where(user => user.IsActive && !string.IsNullOrWhiteSpace(user.Email))
                .DistinctBy(user => user.Email, StringComparer.OrdinalIgnoreCase)
                .OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase)
        ];
    }

    private async Task<IReadOnlyList<UserProfile>> ResolveSubtreeAsync(
        Campaign campaign,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(campaign.AudienceValue, out var managerId))
        {
            return [];
        }

        return await directory.SubtreeAsync(managerId, cancellationToken).ConfigureAwait(false);
    }

    private static EmailMessage BuildInvitation(Campaign campaign, UserProfile recipient)
    {
        var due = campaign.DueDate is { } date
            ? date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
            : "no due date";

        var body = string.Join(
            Environment.NewLine,
            $"Dear {recipient.FullName},",
            string.Empty,
            campaign.Description.Length > 0
                ? campaign.Description
                : $"The appraisal round \"{campaign.Name}\" is now open for you.",
            string.Empty,
            $"Due: {due}",
            "Sign in to PMS-2027 to complete your assessment.");

        return new EmailMessage(recipient.Email, campaign.Name, body);
    }

    private static Dictionary<string, string[]>? Validate(CampaignDraft draft)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            errors["Name"] = ["A campaign needs a name."];
        }

        if (draft.AudienceKind is CampaignAudienceKind.Role or CampaignAudienceKind.Department
            && string.IsNullOrWhiteSpace(draft.AudienceValue))
        {
            errors["AudienceValue"] = ["Choose the role or department this campaign targets."];
        }

        if (draft.AudienceKind == CampaignAudienceKind.SubtreeOf
            && !Guid.TryParse(draft.AudienceValue, out _))
        {
            errors["AudienceValue"] = ["Choose the person whose team should receive this campaign."];
        }

        return errors.Count == 0 ? null : errors;
    }

    private static Dictionary<string, string[]>? Validate(EmailRuleDraft draft)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            errors["Name"] = ["A rule needs a name."];
        }

        if (string.IsNullOrWhiteSpace(draft.Subject))
        {
            errors["Subject"] = ["A rule needs a subject line."];
        }

        if (string.IsNullOrWhiteSpace(draft.BodyTemplate))
        {
            errors["BodyTemplate"] = ["A rule needs a body."];
        }

        if (draft.DelayDays is < 0 or > 365)
        {
            errors["DelayDays"] = ["The delay must be between 0 and 365 days."];
        }

        return errors.Count == 0 ? null : errors;
    }

    private static void Apply(Campaign campaign, CampaignDraft draft)
    {
        campaign.Name = draft.Name.Trim();
        campaign.Description = draft.Description?.Trim() ?? string.Empty;
        campaign.TemplateId = draft.TemplateId;
        campaign.AudienceKind = draft.AudienceKind;
        campaign.AudienceValue = string.IsNullOrWhiteSpace(draft.AudienceValue) ? null : draft.AudienceValue.Trim();
        campaign.ScheduledAt = draft.ScheduledAt;
        campaign.DueDate = draft.DueDate;
        campaign.Status = draft.ScheduledAt is null ? CampaignStatus.Draft : CampaignStatus.Scheduled;
    }

    private static void Apply(EmailAutomationRule rule, EmailRuleDraft draft)
    {
        rule.Name = draft.Name.Trim();
        rule.Trigger = draft.Trigger;
        rule.DelayDays = draft.DelayDays;
        rule.Subject = draft.Subject.Trim();
        rule.BodyTemplate = draft.BodyTemplate;
        rule.IsEnabled = draft.IsEnabled;
    }

    private static CampaignResult<CampaignView> NotFound() =>
        new(CampaignFailureReason.NotFound, "Campaign not found.");

    private static CampaignResult<CampaignView> Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(CampaignFailureReason.Invalid, "The campaign is not valid.", errors);

    private static CampaignView ToView(Campaign campaign) => new(
        campaign.Id,
        campaign.Name,
        campaign.Description,
        campaign.TemplateId,
        campaign.AudienceKind,
        campaign.AudienceValue,
        campaign.Status,
        campaign.ScheduledAt,
        campaign.DueDate,
        campaign.RecipientCount,
        campaign.SentCount,
        campaign.FailedCount,
        campaign.LastRunAt,
        campaign.CancellationReason,
        campaign.CreatedAt,
        campaign.ModifiedAt);

    private static EmailRuleView ToView(EmailAutomationRule rule) => new(
        rule.Id,
        rule.Name,
        rule.Trigger,
        rule.DelayDays,
        rule.Subject,
        rule.BodyTemplate,
        rule.IsEnabled,
        rule.SentCount,
        rule.LastSentAt,
        rule.CreatedAt,
        rule.ModifiedAt);
}
