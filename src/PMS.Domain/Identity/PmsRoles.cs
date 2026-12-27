namespace PMS.Domain.Identity;

/// <summary>
/// Role names used by the PMS workflow. Kept as constants so authorisation attributes,
/// seed data and the frontend all reference the same strings.
/// </summary>
public static class PmsRoles
{
    public const string Faculty = "Faculty";
    public const string Appraiser = "Appraiser";
    public const string Reviewer = "Reviewer";
    public const string Hod = "Hod";
    public const string Dean = "Dean";
    public const string Hr = "Hr";
    public const string ViceChancellor = "ViceChancellor";
    public const string Administrator = "Administrator";

    /// <summary>Every role the platform recognises.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Faculty,
        Appraiser,
        Reviewer,
        Hod,
        Dean,
        Hr,
        ViceChancellor,
        Administrator
    ];

    /// <summary>True when <paramref name="role"/> is a known role name (case-sensitive).</summary>
    public static bool IsKnown(string role) => All.Contains(role, StringComparer.Ordinal);
}
