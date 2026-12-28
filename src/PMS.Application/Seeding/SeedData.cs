namespace PMS.Application.Seeding;

using System.Globalization;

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
        string? AssignedFormKey = null,
        string? MapperCode = null);

    /// <summary>The six named demo accounts, one per role, used by the tests and the runbook.</summary>
    private static IReadOnlyList<SeedUser> DemoUsers { get; } =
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
            AssignedFormKey: "ncap001",
            MapperCode: "NCAP001"),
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

    private static readonly string[] FirstNames =
    [
        "Aarav", "Bikash", "Choden", "Dawa", "Dolma", "Ganga", "Karma", "Kezang", "Kinley", "Leki",
        "Mingma", "Nima", "Pemba", "Phurba", "Rinchen", "Sangay", "Sonam", "Tashi", "Tshering", "Ugyen"
    ];

    private static readonly string[] LastNames =
    [
        "Bhutia", "Chettri", "Dorji", "Gurung", "Lepcha", "Limbu", "Moktan", "Pradhan", "Rai", "Sharma",
        "Sherpa", "Subba", "Tamang", "Thapa", "Wangchuk"
    ];

    private static readonly string[] Departments =
    [
        "Computer Science", "Management", "Commerce", "Economics", "English",
        "Mathematics", "Physics", "Microbiology", "Nursing", "Pharmacy"
    ];

    private const int FacultyCount = 100;
    private const int AppraiserCount = 50;
    private const int ReviewerCount = 10;
    private const int HrCount = 9;
    private const int AdminCount = 1;
    private const int ViceChancellorCount = 2;

    /// <summary>Faculty per appraiser and appraisers per reviewer, so the counts divide evenly.</summary>
    private const int FacultyPerAppraiser = FacultyCount / AppraiserCount;
    private const int AppraisersPerReviewer = AppraiserCount / ReviewerCount;

    /// <summary>
    /// The bulk population: 100 self-appraising faculty, 50 appraisers, 10 reviewers, 9 HR officers,
    /// 1 administrator and 2 vice chancellors. Every appraiser carries two faculty, every reviewer five
    /// appraisers, and the reviewers, HR and the administrator report to a vice chancellor, so the whole
    /// tree is connected and each level has someone to escalate to.
    /// </summary>
    private static List<SeedUser> Population { get; } = BuildPopulation();

    /// <summary>
    /// Every seeded account: the six named demo users followed by the bulk population. Declared after both
    /// sources because static initialisers run in declaration order.
    /// </summary>
    public static IReadOnlyList<SeedUser> Users { get; } = [.. DemoUsers, .. Population];

    private static List<SeedUser> BuildPopulation()
    {
        var users = new List<SeedUser>(FacultyCount + AppraiserCount + ReviewerCount + HrCount + AdminCount + ViceChancellorCount);

        for (var i = 1; i <= ViceChancellorCount; i++)
        {
            users.Add(Person(
                $"vc{i}@pms.local",
                ["ViceChancellor"],
                "Vice Chancellor's Office",
                "Vice Chancellor",
                $"SMU-VC{i.ToString("00", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: null));
        }

        for (var i = 1; i <= AdminCount; i++)
        {
            users.Add(Person(
                $"admin{i}@pms.local",
                ["Administrator"],
                "Information Technology",
                "System Administrator",
                $"SMU-AD{i.ToString("00", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: "vc1@pms.local"));
        }

        for (var i = 1; i <= HrCount; i++)
        {
            users.Add(Person(
                $"hr{i}@pms.local",
                ["Hr"],
                "Human Resources",
                "HR Officer",
                $"SMU-HR{i.ToString("00", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: "vc1@pms.local"));
        }

        for (var i = 1; i <= ReviewerCount; i++)
        {
            // Reviewers split across the two vice chancellors so both roots have a subtree.
            var manager = i % 2 == 1 ? "vc1@pms.local" : "vc2@pms.local";

            users.Add(Person(
                $"reviewer{i}@pms.local",
                ["Reviewer"],
                Departments[(i - 1) % Departments.Length],
                "Reviewer",
                $"SMU-RV{i.ToString("00", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: manager));
        }

        for (var i = 1; i <= AppraiserCount; i++)
        {
            var reviewer = ((i - 1) / AppraisersPerReviewer) + 1;

            users.Add(Person(
                $"appraiser{i}@pms.local",
                ["Appraiser", "Hod"],
                Departments[(i - 1) % Departments.Length],
                "Head of Department",
                $"SMU-AP{i.ToString("00", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: $"reviewer{reviewer}@pms.local",
                appraiser: $"reviewer{reviewer}@pms.local",
                reviewer: "dean@pms.local"));
        }

        for (var i = 1; i <= FacultyCount; i++)
        {
            var appraiser = ((i - 1) / FacultyPerAppraiser) + 1;

            users.Add(Person(
                $"faculty{i}@pms.local",
                ["Faculty"],
                Departments[(appraiser - 1) % Departments.Length],
                "Assistant Professor",
                $"SMU-FA{i.ToString("000", CultureInfo.InvariantCulture)}",
                i,
                reportsTo: $"appraiser{appraiser}@pms.local",
                appraiser: $"appraiser{appraiser}@pms.local",
                reviewer: "dean@pms.local",
                formKey: "ncap001"));
        }

        return users;
    }

    /// <summary>
    /// Builds one person from an index so the name, phone and address stay stable across runs. The index
    /// walks two pools at different rates, which keeps names from repeating in a block.
    /// </summary>
    private static SeedUser Person(
        string email,
        string[] roles,
        string department,
        string designation,
        string employeeNumber,
        int index,
        string? reportsTo,
        string? appraiser = null,
        string? reviewer = null,
        string? formKey = null)
    {
        var first = FirstNames[(index - 1) % FirstNames.Length];
        var last = LastNames[((index - 1) / 2) % LastNames.Length];
        var middle = (char)('A' + ((index - 1) % 26));

        return new SeedUser(
            email,
            $"{first} {middle} {last}",
            roles,
            first,
            middle.ToString(),
            last,
            employeeNumber,
            department,
            designation,
            $"+91 9000{index.ToString("00000", CultureInfo.InvariantCulture)}",
            reportsTo,
            appraiser,
            reviewer,
            formKey,
            formKey?.ToUpperInvariant());
    }
}
