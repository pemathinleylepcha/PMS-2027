using PMS.Domain.Campaigns;

namespace PMS.Application.Campaigns;

/// <summary>Why a campaign operation did not succeed. Mapped to a status code by the API.</summary>
public enum CampaignFailureReason
{
    NotFound = 0,
    Invalid = 1,
    Conflict = 2
}

/// <summary>Outcome of a campaign operation: either a value or a failure with a message.</summary>
public sealed class CampaignResult<T>
    where T : class
{
    public CampaignResult(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        Value = value;
    }

    public CampaignResult(
        CampaignFailureReason failure,
        string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        Failure = failure;
        Message = message;
        Errors = errors;
    }

    public T? Value { get; }

    public CampaignFailureReason? Failure { get; }

    public string? Message { get; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public bool Succeeded => Failure is null;
}

/// <summary>One campaign as the dashboard reads it.</summary>
public sealed record CampaignView(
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

/// <summary>One automation rule as the dashboard reads it.</summary>
public sealed record EmailRuleView(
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

/// <summary>The fields a campaign is created or replaced with.</summary>
public sealed record CampaignDraft(
    string Name,
    string Description,
    Guid? TemplateId,
    CampaignAudienceKind AudienceKind,
    string? AudienceValue,
    DateTimeOffset? ScheduledAt,
    DateOnly? DueDate);

/// <summary>The fields an automation rule is created or replaced with.</summary>
public sealed record EmailRuleDraft(
    string Name,
    EmailTrigger Trigger,
    int DelayDays,
    string Subject,
    string BodyTemplate,
    bool IsEnabled);

/// <summary>Result of launching a campaign: how many invitations went out and how many failed.</summary>
public sealed record CampaignLaunch(int Recipients, int Sent, int Failed);

/// <summary>Confirmation that a campaign or rule was removed.</summary>
public sealed record CampaignDeleted(bool Removed);

/// <summary>Counts for the administration dashboard's campaign panel.</summary>
public sealed record CampaignStats(
    int Total,
    int Draft,
    int Scheduled,
    int Running,
    int Completed,
    int Cancelled,
    int InvitationsSent,
    int AutomationRules,
    int AutomationEnabled);
