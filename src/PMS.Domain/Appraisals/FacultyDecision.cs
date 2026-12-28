namespace PMS.Domain.Appraisals;

/// <summary>
/// The faculty member's response to the appraiser's assessment (B). Agreeing accepts the score and
/// moves the appraisal on to HR; disagreeing records a dispute for the Dean to resolve.
/// </summary>
public enum FacultyDecision
{
    /// <summary>The faculty member accepts the appraiser's assessment.</summary>
    Agree = 0,

    /// <summary>The faculty member disputes the appraiser's assessment.</summary>
    Disagree = 1
}
