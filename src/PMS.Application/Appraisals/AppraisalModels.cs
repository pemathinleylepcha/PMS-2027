using System.Text.Json;
using PMS.Domain.Appraisals;

namespace PMS.Application.Appraisals;

/// <summary>Why an appraisal operation did not succeed. Mapped to a status code by the API.</summary>
public enum AppraisalFailureReason
{
    NotFound = 0,
    Conflict = 1,
    Forbidden = 2,
    InvalidSubmission = 3,
    InvalidState = 4
}

/// <summary>
/// Outcome of an appraisal operation: either a value or a failure with a message and, for validation
/// failures, per-field errors keyed by the form field name.
/// </summary>
public sealed class AppraisalResult<T>
    where T : class
{
    public AppraisalResult(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        Value = value;
    }

    public AppraisalResult(
        AppraisalFailureReason failure,
        string message,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        Failure = failure;
        Message = message;
        Errors = errors;
    }

    public T? Value { get; }

    public AppraisalFailureReason? Failure { get; }

    public string? Message { get; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public bool Succeeded => Failure is null;
}

/// <summary>
/// Starts an appraisal by submitting the self-appraisal (A). The appraiser is taken from the faculty
/// member's directory profile, never from the request, so a caller cannot choose their own appraiser.
/// </summary>
public sealed record StartAppraisalCommand(
    Guid TemplateId,
    IReadOnlyDictionary<string, JsonElement> Data,
    Guid FacultyUserId,
    string FacultyEmail);

/// <summary>Submits the appraiser's assessment (B) for an appraisal awaiting one.</summary>
public sealed record SubmitAppraiserAssessmentCommand(
    Guid AppraisalId,
    IReadOnlyDictionary<string, JsonElement> Data,
    Guid ActorUserId,
    string ActorEmail);

/// <summary>Records the faculty member's agree or disagree response to B.</summary>
public sealed record RecordFacultyDecisionCommand(
    Guid AppraisalId,
    FacultyDecision Decision,
    string? Comment,
    Guid ActorUserId);

/// <summary>
/// Records the reviewer's resolution of a disputed appraisal. The reviewer is the person the directory
/// names on the appraisal, so a Dean settles the difference between the faculty member and the HoD.
/// </summary>
public sealed record RecordReviewerDecisionCommand(
    Guid AppraisalId,
    string? Comment,
    Guid ActorUserId,
    IReadOnlyDictionary<string, decimal>? Adjustments = null);

/// <summary>
/// One person in an appraiser's team, with whether their self-appraisal has arrived. A row with no
/// appraisal is someone still outstanding.
/// </summary>
public sealed record TeamAppraisalRow(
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
    string? Decision,
    DateTimeOffset? SubmittedAt);

/// <summary>An appraisal as it appears in a list.</summary>
public sealed record AppraisalSummary(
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

/// <summary>
/// One appraisal with both submissions' answers, so a reviewer can compare A and B side by side
/// without a second round trip.
/// </summary>
public sealed record AppraisalDetail(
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
    string? ReviewerAdjustmentsJson,
    decimal? ReviewedScore,
    string SelfDataJson,
    string? AppraiserDataJson,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);
