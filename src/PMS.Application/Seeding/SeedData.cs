namespace PMS.Application.Seeding;

/// <summary>
/// The single definition of what development and test data looks like. Both the in-memory and SQL
/// seeders read from here, so the two paths cannot drift apart.
/// </summary>
public static class SeedData
{
    /// <summary>
    /// One seeded account. The hierarchy links are expressed as email addresses because the ids are
    /// generated at insert time; each seeder resolves them in a second pass.
    /// </summary>
    public sealed record SeedUser(
        string Email,
        string DisplayName,
        string[] Roles,
        string FirstName = "",
        string MiddleName = "",
        string LastName = "",
        string EmployeeNumber = "",
        string Department = "",
        string Designation = "",
        string Phone = "",
        string? ReportsToEmail = null,
        string? AppraiserEmail = null,
        string? ReviewerEmail = null,
        string? AssignedFormKey = null);

    /// <summary>
    /// One account per PMS role, so every stage of the appraisal workflow can be exercised locally.
    /// Addresses use the reserved <c>.local</c> suffix and never resolve to a real mailbox. The chain is
    /// Faculty → HOD → Dean → Vice Chancellor, with HR and the administrator reporting to the VC.
    /// </summary>
    public static IReadOnlyList<SeedUser> Users { get; } =
    [
        new(
            "vc@pms.local",
            "Vice Chancellor",
            ["ViceChancellor"],
            "Vikram",
            "",
            "Chancellor",
            "SMU-0001",
            "Vice Chancellor's Office",
            "Vice Chancellor",
            "+91 90000 00001"),
        new(
            "dean@pms.local",
            "Dean, SMIMS",
            ["Dean"],
            "Deki",
            "Lhamu",
            "Sherpa",
            "SMU-0002",
            "SMIMS",
            "Dean",
            "+91 90000 00002",
            ReportsToEmail: "vc@pms.local",
            AppraiserEmail: "vc@pms.local"),
        new(
            "hod@pms.local",
            "Head of Department",
            ["Hod"],
            "Hari",
            "",
            "Pradhan",
            "SMU-0003",
            "Computer Science",
            "Head of Department",
            "+91 90000 00003",
            ReportsToEmail: "dean@pms.local",
            AppraiserEmail: "dean@pms.local"),
        new(
            "faculty@pms.local",
            "Faculty Member",
            ["Faculty"],
            "Pema",
            "T",
            "Lepcha",
            "SMU-0004",
            "Computer Science",
            "Assistant Professor",
            "+91 90000 00004",
            ReportsToEmail: "hod@pms.local",
            AppraiserEmail: "hod@pms.local",
            ReviewerEmail: "dean@pms.local",
            AssignedFormKey: "appraisal-teaching-only"),
        new(
            "hr@pms.local",
            "HR Officer",
            ["Hr"],
            "Sonam",
            "",
            "Bhutia",
            "SMU-0005",
            "Human Resources",
            "HR Officer",
            "+91 90000 00005",
            ReportsToEmail: "vc@pms.local",
            AppraiserEmail: "vc@pms.local"),
        new(
            "admin@pms.local",
            "Administrator",
            ["Administrator"],
            "Admin",
            "",
            "User",
            "SMU-0006",
            "Information Technology",
            "System Administrator",
            "+91 90000 00006",
            ReportsToEmail: "vc@pms.local",
            AppraiserEmail: "vc@pms.local")
    ];

    /// <summary>Upper-invariant form used for lookups and uniqueness, matching the auth service.</summary>
    public static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
