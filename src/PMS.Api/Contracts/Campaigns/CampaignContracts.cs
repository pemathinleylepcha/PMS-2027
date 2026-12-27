using PMS.Domain.Campaigns;

namespace PMS.Api.Contracts.Campaigns;

/// <summary>One campaign as the dashboard reads it.</summary>
public sealed record CampaignResponse(
    Guid Id,
    string Name,
    string Description,
    Guid? TemplateId,
    CampaignAudienceKind AudienceKind,
    string? AudienceValue,
    CampaignStatus Status,
    DateTimeOffset? ScheduledAt,
    DateOnly? DueDate,
    int RecipientCount,
    int SentCount,
    int FailedCount,
    DateTimeOffset? LastRunAt,
    string? CancellationReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>Creates or replaces a campaign.</summary>
public sealed record CampaignRequest(
    string Name,
    string? Description,
    Guid? TemplateId,
    CampaignAudienceKind AudienceKind,
    string? AudienceValue,
    DateTimeOffset? ScheduledAt,
    DateOnly? DueDate);

/// <summary>Outcome of a launch: how many invitations went out and how many failed.</summary>
public sealed record CampaignLaunchResponse(int Recipients, int Sent, int Failed);

/// <summary>Cancels a campaign with an optional reason.</summary>
public sealed record CancelCampaignRequest(string? Reason);

/// <summary>One automation rule as the dashboard reads it.</summary>
public sealed record EmailRuleResponse(
    Guid Id,
    string Name,
    EmailTrigger Trigger,
    int DelayDays,
    string Subject,
    string BodyTemplate,
    bool IsEnabled,
    int SentCount,
    DateTimeOffset? LastSentAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>Creates or replaces an automation rule.</summary>
public sealed record EmailRuleRequest(
    string Name,
    EmailTrigger Trigger,
    int DelayDays,
    string Subject,
    string BodyTemplate,
    bool IsEnabled);

/// <summary>Counts for the campaign panel.</summary>
public sealed record CampaignStatsResponse(
    int Total,
    int Draft,
    int Scheduled,
    int Running,
    int Completed,
    int Cancelled,
    int InvitationsSent,
    int AutomationRules,
    int AutomationEnabled);

/// <summary>The trigger names the platform recognises, for populating a picker.</summary>
public sealed record EmailTriggerResponse(EmailTrigger Value, string Name);
