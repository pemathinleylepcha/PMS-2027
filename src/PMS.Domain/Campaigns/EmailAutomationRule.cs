using PMS.Domain.Common;

namespace PMS.Domain.Campaigns;

/// <summary>The workflow events an automation rule can react to.</summary>
public enum EmailTrigger
{
    CampaignInvite = 0,
    SubmissionReminder = 1,
    SubmissionReceived = 2,
    AppraisalApproved = 3,
    AppraisalRejected = 4
}

/// <summary>
/// A reusable email that fires on a workflow event, optionally after a delay. Bodies are plain text with
/// <c>{{placeholders}}</c> that the sender substitutes from the event, so an administrator can reword a
/// message without a deployment.
/// </summary>
public sealed class EmailAutomationRule : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public EmailTrigger Trigger { get; set; }

    /// <summary>Days to wait before sending. Zero sends immediately.</summary>
    public int DelayDays { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string BodyTemplate { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    /// <summary>How many times this rule has fired, for the dashboard.</summary>
    public int SentCount { get; set; }

    public DateTimeOffset? LastSentAt { get; set; }
}
