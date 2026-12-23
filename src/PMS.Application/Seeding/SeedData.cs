namespace PMS.Application.Seeding;

/// <summary>
/// The single definition of what development and test data looks like. Both the in-memory and SQL
/// seeders read from here, so the two paths cannot drift apart.
/// </summary>
public static class SeedData
{
    /// <summary>One seeded account: a sign-in address, a display name and the roles it holds.</summary>
    public sealed record SeedUser(string Email, string DisplayName, string[] Roles);

    /// <summary>
    /// One account per PMS role, so every stage of the appraisal workflow can be exercised locally.
    /// Addresses use the reserved <c>.local</c> suffix and never resolve to a real mailbox.
    /// </summary>
    public static IReadOnlyList<SeedUser> Users { get; } =
    [
        new("faculty@pms.local", "Faculty Member", ["Faculty"]),
        new("hod@pms.local", "Head of Department", ["Hod"]),
        new("dean@pms.local", "Dean, SMIMS", ["Dean"]),
        new("hr@pms.local", "HR Officer", ["Hr"]),
        new("vc@pms.local", "Vice Chancellor", ["ViceChancellor"]),
        new("admin@pms.local", "Administrator", ["Administrator"])
    ];

    /// <summary>Upper-invariant form used for lookups and uniqueness, matching the auth service.</summary>
    public static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
