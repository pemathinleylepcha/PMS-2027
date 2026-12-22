namespace PMS.Domain.Appraisals;

/// <summary>
/// The permitted state machine for an appraisal. Derived from the PMS flow chart:
/// self-appraisal → HOD → faculty accept/reject → (Dean intervention) → HR → Dean → normalization → VC → closed.
/// </summary>
public static class AppraisalWorkflow
{
    private static readonly Dictionary<AppraisalStatus, AppraisalStatus[]> Allowed = new()
    {
        [AppraisalStatus.Draft] = [AppraisalStatus.SubmittedToHod],
        [AppraisalStatus.SubmittedToHod] = [AppraisalStatus.HodAssessmentCompleted],
        [AppraisalStatus.HodAssessmentCompleted] = [AppraisalStatus.AcceptedByFaculty, AppraisalStatus.RejectedByFaculty],
        [AppraisalStatus.AcceptedByFaculty] = [AppraisalStatus.ForwardedToHr],
        [AppraisalStatus.RejectedByFaculty] = [AppraisalStatus.DeanIntervention],
        [AppraisalStatus.DeanIntervention] = [AppraisalStatus.ForwardedToHr],
        [AppraisalStatus.ForwardedToHr] = [AppraisalStatus.HrModeration],
        [AppraisalStatus.HrModeration] = [AppraisalStatus.DeanApproval],
        [AppraisalStatus.DeanApproval] = [AppraisalStatus.Normalization],
        [AppraisalStatus.Normalization] = [AppraisalStatus.ViceChancellorReview],
        [AppraisalStatus.ViceChancellorReview] = [AppraisalStatus.Finalized],
        [AppraisalStatus.Finalized] = []
    };

    /// <summary>Returns true when <paramref name="from"/> may move to <paramref name="to"/>.</summary>
    public static bool CanTransition(AppraisalStatus from, AppraisalStatus to) =>
        Allowed.TryGetValue(from, out var targets) && Array.IndexOf(targets, to) >= 0;

    /// <summary>Returns the states reachable from <paramref name="from"/>.</summary>
    public static IReadOnlyList<AppraisalStatus> NextStates(AppraisalStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>True when no further transition is possible.</summary>
    public static bool IsTerminal(AppraisalStatus status) => NextStates(status).Count == 0;
}
