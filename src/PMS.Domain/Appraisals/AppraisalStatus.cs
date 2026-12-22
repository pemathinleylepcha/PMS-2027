namespace PMS.Domain.Appraisals;

/// <summary>
/// Lifecycle states of a faculty performance appraisal, in the order defined by the PMS flow chart.
/// </summary>
public enum AppraisalStatus
{
    /// <summary>Faculty is completing the self-appraisal.</summary>
    Draft = 0,

    /// <summary>Self-appraisal submitted to the HOD / reporting manager.</summary>
    SubmittedToHod = 1,

    /// <summary>HOD has scored the appraisal and returned it to the faculty member.</summary>
    HodAssessmentCompleted = 2,

    /// <summary>Faculty member accepted the HOD score.</summary>
    AcceptedByFaculty = 3,

    /// <summary>Faculty member rejected the HOD score and recorded reasons.</summary>
    RejectedByFaculty = 4,

    /// <summary>Dean, SMIMS is resolving the score difference between faculty and HOD.</summary>
    DeanIntervention = 5,

    /// <summary>Assessment handed to HR for processing.</summary>
    ForwardedToHr = 6,

    /// <summary>HR is consolidating scores and preparing the Bell Curve distribution.</summary>
    HrModeration = 7,

    /// <summary>Moderated scores presented to the Dean, SMIMS for approval.</summary>
    DeanApproval = 8,

    /// <summary>Normalization and finalization of scores and grading distribution.</summary>
    Normalization = 9,

    /// <summary>Finalized PMS data presented to the Vice Chancellor, SMU.</summary>
    ViceChancellorReview = 10,

    /// <summary>Grading approved and the appraisal closed.</summary>
    Finalized = 11
}
