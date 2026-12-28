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

    /// <summary>Submits the appraiser's assessment (B) for an appraisal awaiting one.</summary>
    Task<AppraisalResult<AppraisalDetail>> SubmitAppraiserAssessmentAsync(
        SubmitAppraiserAssessmentCommand command,
        CancellationToken cancellationToken);

    /// <summary>Records the faculty member's agree or disagree response to B.</summary>
    Task<AppraisalResult<AppraisalDetail>> RecordDecisionAsync(
        RecordFacultyDecisionCommand command,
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
}
