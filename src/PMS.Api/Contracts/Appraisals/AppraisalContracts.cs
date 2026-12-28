using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace PMS.Api.Contracts.Appraisals;

/// <summary>Starts an appraisal by submitting the self-appraisal (A).</summary>
public sealed record StartAppraisalRequest(
    [Required] Guid TemplateId,
    [Required] Dictionary<string, JsonElement> Data);

/// <summary>Submits the appraiser's assessment (B) for an appraisal awaiting one.</summary>
public sealed record SubmitAppraiserAssessmentRequest([Required] Dictionary<string, JsonElement> Data);

/// <summary>
/// The faculty member's response to B. <see cref="Decision"/> is "Agree" or "Disagree"; a
/// disagreement must carry a reason in <see cref="Comment"/>.
/// </summary>
public sealed record RecordDecisionRequest(
    [Required] string Decision,
    string? Comment);

/// <summary>The reviewer's note when settling a disputed appraisal.</summary>
public sealed record RecordReviewerDecisionRequest(
    string? Comment,
    IReadOnlyDictionary<string, decimal>? Adjustments = null);

/// <summary>One person in an appraiser's team, with whether their self-appraisal has arrived.</summary>
public sealed record TeamAppraisalRowResponse(
    Guid UserId,
    string Email,
    string FullName,
    string Initials,
    string Department,
    string Designation,
    bool HasSubmitted,
    Guid? AppraisalId,
    string? Status,
    decimal? SelfScore,
    decimal? AppraiserScore,
    DateTimeOffset? SubmittedAt);

/// <summary>An appraisal as it appears in a list.</summary>
public sealed record AppraisalSummaryResponse(
    Guid Id,
    Guid FacultyUserId,
    string FacultyEmail,
    Guid AppraiserUserId,
    string TemplateKey,
    int TemplateVersion,
    string Status,
    decimal SelfScore,
    decimal? AppraiserScore,
    string? Decision,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>One appraisal with both submissions' answers, so A and B can be compared side by side.</summary>
public sealed record AppraisalDetailResponse(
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
    string? ReviewerComment,
    JsonElement? ReviewerAdjustments,
    decimal? ReviewedScore,
    JsonElement SelfData,
    JsonElement? AppraiserData,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);
