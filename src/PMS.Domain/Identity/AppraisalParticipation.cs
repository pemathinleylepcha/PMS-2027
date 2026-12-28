namespace PMS.Domain.Identity;

/// <summary>
/// Who takes part in an appraisal by filling a form, taken from the PMS participation chart. The Vice
/// Chancellor, administrators and HR take a passive administrative part, the Dean reviews without ever
/// filling, and a head of department may fill their own self-appraisal while always appraising the
/// people under them.
/// </summary>
public static class AppraisalParticipation
{
    private static readonly string[] FillingRoles =
    [
        PmsRoles.Faculty,
        PmsRoles.Appraiser,
        PmsRoles.Hod
    ];

    /// <summary>True when a person holding any of <paramref name="roles"/> fills a self-appraisal.</summary>
    public static bool FillsSelfAppraisal(IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        return roles.Any(role => Array.IndexOf(FillingRoles, role) >= 0);
    }

    /// <summary>
    /// True when the person only reviews or administers. A passive participant never fills a form, so a
    /// submission from them is refused however the form was reached.
    /// </summary>
    public static bool IsPassive(IEnumerable<string> roles) => !FillsSelfAppraisal(roles);
}
