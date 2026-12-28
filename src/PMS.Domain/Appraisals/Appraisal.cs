using PMS.Domain.Common;

namespace PMS.Domain.Appraisals;

/// <summary>
/// One faculty member's appraisal for one form: the self-appraisal (A), the appraiser's assessment (B)
/// and the faculty member's response to B. The record is created when A is submitted, so an appraisal
/// never exists without a self-appraisal behind it, and the two submissions are referenced rather than
/// copied so the stored answers stay the single source of truth.
/// </summary>
public sealed class Appraisal : Entity
{
    /// <summary>The faculty member being appraised.</summary>
    public Guid FacultyUserId { get; set; }

    public string FacultyEmail { get; set; } = string.Empty;

    /// <summary>The person who scores B. Taken from the directory when the appraisal is created.</summary>
    public Guid AppraiserUserId { get; set; }

    /// <summary>The reviewer who settles a disputed section, when the directory names one.</summary>
    public Guid? ReviewerUserId { get; set; }

    public Guid TemplateId { get; set; }

    public string TemplateKey { get; set; } = string.Empty;

    public int TemplateVersion { get; set; }

    /// <summary>The self-appraisal submission (A).</summary>
    public Guid SelfSubmissionId { get; set; }

    /// <summary>The appraiser's submission (B). Null until the appraiser has scored the appraisal.</summary>
    public Guid? AppraiserSubmissionId { get; set; }

    public AppraisalStatus Status { get; set; } = AppraisalStatus.SubmittedToHod;

    /// <summary>Weighted total of A, out of 100.</summary>
    public decimal SelfScore { get; set; }

    /// <summary>Weighted total of B, out of 100. Null until the appraiser has submitted.</summary>
    public decimal? AppraiserScore { get; set; }

    public FacultyDecision? Decision { get; set; }

    /// <summary>The faculty member's reason when disagreeing. Required for a disagreement.</summary>
    public string? DecisionComment { get; set; }

    public DateTimeOffset? DecidedAt { get; set; }

    /// <summary>The reviewer's note when settling a disputed appraisal.</summary>
    public string? ReviewerComment { get; set; }

    /// <summary>
    /// The reviewer's per-section adjustments as JSON, keyed by section id. Kept as text so the store
    /// does not need a complex-type mapping for a value that is only ever read back whole.
    /// </summary>
    public string? ReviewerAdjustmentsJson { get; set; }

    /// <summary>The appraiser's total after the reviewer's adjustments, out of 100.</summary>
    public decimal? ReviewedScore { get; set; }

    public DateTimeOffset? ReviewedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ModifiedAt { get; set; }

    /// <summary>
    /// Records the appraiser's assessment and moves the appraisal to
    /// <see cref="AppraisalStatus.HodAssessmentCompleted"/>. Returns false when the appraisal is not
    /// waiting for an appraiser, so a second submission cannot overwrite the first.
    /// </summary>
    public bool TryRecordAppraiserAssessment(Guid submissionId, decimal score, DateTimeOffset at)
    {
        if (!AppraisalWorkflow.CanTransition(Status, AppraisalStatus.HodAssessmentCompleted))
        {
            return false;
        }

        AppraiserSubmissionId = submissionId;
        AppraiserScore = score;
        Status = AppraisalStatus.HodAssessmentCompleted;
        ModifiedAt = at;

        return true;
    }

    /// <summary>
    /// Records the faculty member's response to B. Agreeing moves to
    /// <see cref="AppraisalStatus.AcceptedByFaculty"/>, disagreeing to
    /// <see cref="AppraisalStatus.RejectedByFaculty"/>. Returns false when the appraisal is not awaiting
    /// a decision.
    /// </summary>
    public bool TryRecordDecision(FacultyDecision decision, string? comment, DateTimeOffset at)
    {
        var target = decision == FacultyDecision.Agree
            ? AppraisalStatus.AcceptedByFaculty
            : AppraisalStatus.RejectedByFaculty;

        if (!AppraisalWorkflow.CanTransition(Status, target))
        {
            return false;
        }

        Decision = decision;
        DecisionComment = comment;
        DecidedAt = at;
        Status = target;
        ModifiedAt = at;

        return true;
    }

    /// <summary>True while the appraisal is still open, so a duplicate can be refused.</summary>
    public bool IsOpen => !AppraisalWorkflow.IsTerminal(Status);

    /// <summary>
    /// Records the reviewer's resolution of a disputed appraisal, moving it on to
    /// <see cref="AppraisalStatus.ForwardedToHr"/>. A rejection lands in
    /// <see cref="AppraisalStatus.RejectedByFaculty"/>, so the reviewer's act is the Dean intervention
    /// itself: the appraisal steps through <see cref="AppraisalStatus.DeanIntervention"/> first, which
    /// keeps every move inside the state machine. Returns false when the appraisal is not awaiting a
    /// reviewer, so an undisputed appraisal cannot be settled this way.
    /// </summary>
    public bool TryRecordReviewerDecision(
        string? comment,
        string? adjustmentsJson,
        decimal? reviewedScore,
        DateTimeOffset at)
    {
        if (Status == AppraisalStatus.RejectedByFaculty)
        {
            if (!AppraisalWorkflow.CanTransition(Status, AppraisalStatus.DeanIntervention))
            {
                return false;
            }

            Status = AppraisalStatus.DeanIntervention;
        }

        if (!AppraisalWorkflow.CanTransition(Status, AppraisalStatus.ForwardedToHr))
        {
            return false;
        }

        ReviewerComment = comment;
        ReviewerAdjustmentsJson = adjustmentsJson;
        ReviewedScore = reviewedScore;
        ReviewedAt = at;
        Status = AppraisalStatus.ForwardedToHr;
        ModifiedAt = at;

        return true;
    }
}
