namespace PMS.Application.Appraisals;

/// <summary>
/// Use cases for the appraisal cycle: the faculty member submits A, the appraiser scores B, and the
/// faculty member agrees or disagrees with B.
/// </summary>
public interface IAppraisalService
{
    /// <summary>Submits the self-appraisal (A) and creates the appraisal record.</summary>
    Task<AppraisalResult<AppraisalDetail>> StartAsync(
        StartAppraisalCommand command,
        CancellationToken cancellationToken);

    /// <summary>
    /// Creates the appraisal record for a submission that was already stored, when the submitter has an
    /// appraiser and no open appraisal exists for the same form. Idempotent, so a plain form submission
    /// still puts the self-appraisal in front of the appraiser.
    /// </summary>
    Task EnsureForSubmissionAsync(
        Guid submissionId,
        Guid facultyUserId,
        string facultyEmail,
        CancellationToken cancellationToken);

    /// <summary>Submits the appraiser's assessment (B) for an appraisal awaiting one.</summary>
    Task<AppraisalResult<AppraisalDetail>> SubmitAppraiserAssessmentAsync(
        SubmitAppraiserAssessmentCommand command,
        CancellationToken cancellationToken);

    /// <summary>Records the faculty member's agree or disagree response to B.</summary>
    Task<AppraisalResult<AppraisalDetail>> RecordDecisionAsync(
        RecordFacultyDecisionCommand command,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records the reviewer's resolution of a disputed appraisal. Only the reviewer named on the
    /// appraisal may call this, and only while it is in <c>DeanIntervention</c>.
    /// </summary>
    Task<AppraisalResult<AppraisalDetail>> RecordReviewerDecisionAsync(
        RecordReviewerDecisionCommand command,
        CancellationToken cancellationToken);

    /// <summary>
    /// Appraisals newest first. Pass <paramref name="facultyUserId"/> for one person's own appraisals,
    /// <paramref name="appraiserUserId"/> for the ones assigned to an appraiser, or neither for all.
    /// </summary>
    Task<IReadOnlyList<AppraisalSummary>> ListAsync(
        Guid? facultyUserId,
        Guid? appraiserUserId,
        CancellationToken cancellationToken);

    Task<AppraisalResult<AppraisalDetail>> GetAsync(Guid appraisalId, CancellationToken cancellationToken);

    /// <summary>
    /// Everyone below <paramref name="appraiserUserId"/> with whether they have submitted, so a Head of
    /// Department can see at a glance who is still outstanding.
    /// </summary>
    Task<IReadOnlyList<TeamAppraisalRow>> ListTeamAsync(
        Guid appraiserUserId,
        CancellationToken cancellationToken);
}
