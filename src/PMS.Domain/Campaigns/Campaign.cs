using PMS.Domain.Common;

namespace PMS.Domain.Campaigns;

/// <summary>Where a campaign stands. Only a draft or a scheduled campaign can be launched.</summary>
public enum CampaignStatus
{
    Draft = 0,
    Scheduled = 1,
    Running = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>How a campaign picks its recipients from the directory.</summary>
public enum CampaignAudienceKind
{
    Everyone = 0,
    Role = 1,
    Department = 2,
    SubtreeOf = 3
}

/// <summary>
/// An appraisal round: one form sent to a chosen slice of the directory, with an optional due date.
/// Recipients are resolved when the campaign is launched, not when it is created, so a person added to
/// the directory between drafting and launching still receives the invitation.
/// </summary>
public sealed class Campaign : AuditableEntity
{
    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>The template the recipients are asked to complete. Null for a plain announcement.</summary>
    public Guid? TemplateId { get; set; }

    public CampaignAudienceKind AudienceKind { get; set; }

    /// <summary>Role name, department name or user id, depending on <see cref="AudienceKind"/>.</summary>
    public string? AudienceValue { get; set; }

    public CampaignStatus Status { get; set; } = CampaignStatus.Draft;

    public DateTimeOffset? ScheduledAt { get; set; }

    public DateOnly? DueDate { get; set; }

    public int RecipientCount { get; set; }

    public int SentCount { get; set; }

    public int FailedCount { get; set; }

    public DateTimeOffset? LastRunAt { get; set; }

    /// <summary>Free-text note recorded when the campaign is cancelled.</summary>
    public string? CancellationReason { get; set; }
}
