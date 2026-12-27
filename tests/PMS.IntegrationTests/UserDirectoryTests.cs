using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PMS.Application.Seeding;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the people directory: the profile fields, role enforcement, the reporting hierarchy and the
/// cycle guard that keeps the tree walkable.
/// </summary>
public sealed class UserDirectoryTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private static readonly string[] FacultyRole = ["Faculty"];
    private static readonly string[] HodRole = ["Hod"];
    private static readonly string[] ViceChancellorRole = ["ViceChancellor"];
    private static readonly string[] UnknownRole = ["Wizard"];

    [Fact]
    public async Task Directory_rejects_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/users", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_signed_in_user_can_read_the_directory_but_not_write_it()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var list = await TestApi.SendAsync(client, token, HttpMethod.Get, "/api/users");

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        using var create = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users",
            NewUser("blocked@pms.local", "SMU-9001"));

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Seeded_users_carry_their_profile_and_hierarchy()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users");

        Assert.NotNull(users);

        var faculty = Assert.Single(users, user => user.Email == "faculty@pms.local");
        var hod = Assert.Single(users, user => user.Email == "hod@pms.local");
        var dean = Assert.Single(users, user => user.Email == "dean@pms.local");

        Assert.Equal("Pema", faculty.FirstName);
        Assert.Equal("Lepcha", faculty.LastName);
        Assert.Equal("Pema T Lepcha", faculty.FullName);
        Assert.Equal("SMU-0004", faculty.EmployeeNumber);
        Assert.Equal("Computer Science", faculty.Department);
        Assert.Equal("Assistant Professor", faculty.Designation);
        Assert.Equal("appraisal-teaching-only", faculty.AssignedFormKey);
        Assert.Equal(hod.Id, faculty.ReportsToUserId);
        Assert.Equal(hod.Id, faculty.AppraiserUserId);
        Assert.Equal(dean.Id, faculty.ReviewerUserId);
        Assert.Equal(dean.Id, hod.ReportsToUserId);
    }

    [Fact]
    public async Task The_org_tree_nests_each_person_under_their_manager()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var roots = await TestApi.GetAsync<OrgNodeDto[]>(client, token, "/api/users/org-tree");

        Assert.NotNull(roots);

        var vc = Assert.Single(roots, node => node.Email == "vc@pms.local");
        var dean = Assert.Single(vc.Reports, node => node.Email == "dean@pms.local");
        var hod = Assert.Single(dean.Reports, node => node.Email == "hod@pms.local");
        var faculty = Assert.Single(hod.Reports, node => node.Email == "faculty@pms.local");

        Assert.Empty(faculty.Reports);
    }

    [Fact]
    public async Task Direct_reports_returns_only_the_people_who_report_to_one_person()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users");
        var hod = Assert.Single(users!, user => user.Email == "hod@pms.local");

        var reports = await TestApi.GetAsync<UserDto[]>(client, token, $"/api/users/{hod.Id}/reports");

        Assert.NotNull(reports);
        var faculty = Assert.Single(reports);
        Assert.Equal("faculty@pms.local", faculty.Email);
    }

    [Fact]
    public async Task An_administrator_can_create_update_and_delete_a_person()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<UserDto>(
            client,
            token,
            "/api/users",
            NewUser("new.hire@pms.local", "SMU-9100"));

        Assert.NotNull(created);
        Assert.Equal("New Hire", created.FullName);
        Assert.Equal("SMU-9100", created.EmployeeNumber);
        Assert.Contains("Faculty", created.Roles);

        var updated = await TestApi.PutAsync<UserDto>(
            client,
            token,
            $"/api/users/{created.Id}",
            new
            {
                firstName = "New",
                middleName = "A",
                lastName = "Hire",
                employeeNumber = "SMU-9100",
                department = "Management",
                designation = "Associate Professor",
                phone = "+91 90000 09100",
                photoPath = (string?)null,
                reportsToUserId = (Guid?)null,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = "appraisal-teaching-only",
                markingDataPath = (string?)null,
                isActive = true,
                roles = HodRole
            });

        Assert.NotNull(updated);
        Assert.Equal("New A Hire", updated.FullName);
        Assert.Equal("Associate Professor", updated.Designation);
        Assert.Equal("Management", updated.Department);
        Assert.Equal("appraisal-teaching-only", updated.AssignedFormKey);
        Assert.Contains("Hod", updated.Roles);

        using var delete = await TestApi.SendAsync(client, token, HttpMethod.Delete, $"/api/users/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var afterDelete = await TestApi.SendAsync(client, token, HttpMethod.Get, $"/api/users/{created.Id}");

        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Creating_a_person_with_a_duplicate_email_is_a_conflict()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users",
            NewUser("faculty@pms.local", "SMU-9200"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("USER_EXISTS", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_duplicate_employee_number_is_rejected()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users",
            NewUser("clash@pms.local", "SMU-0004"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("USER_INVALID", problem.GetProperty("code").GetString());
        Assert.Contains("EmployeeNumber", problem.GetProperty("errors").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_role_is_rejected()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users",
            new
            {
                email = "wizard@pms.local",
                firstName = "Wizard",
                middleName = (string?)null,
                lastName = "Of Oz",
                employeeNumber = "SMU-9300",
                department = "Magic",
                designation = "Wizard",
                phone = (string?)null,
                photoPath = (string?)null,
                reportsToUserId = (Guid?)null,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = (string?)null,
                markingDataPath = (string?)null,
                isActive = true,
                roles = UnknownRole
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Contains("Wizard", problem.GetProperty("errors").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_manager_link_that_would_close_a_loop_is_rejected()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users");
        var vc = Assert.Single(users!, user => user.Email == "vc@pms.local");
        var faculty = Assert.Single(users!, user => user.Email == "faculty@pms.local");

        // The VC sits at the top; making them report to a faculty member would close the loop
        // VC -> Dean -> HOD -> Faculty -> VC.
        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Put,
            $"/api/users/{vc.Id}",
            new
            {
                firstName = vc.FirstName,
                middleName = vc.MiddleName,
                lastName = vc.LastName,
                employeeNumber = vc.EmployeeNumber,
                department = vc.Department,
                designation = vc.Designation,
                phone = vc.Phone,
                photoPath = (string?)null,
                reportsToUserId = faculty.Id,
                appraiserUserId = (Guid?)null,
                reviewerUserId = (Guid?)null,
                assignedFormKey = (string?)null,
                markingDataPath = (string?)null,
                isActive = true,
                roles = ViceChancellorRole
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("USER_INVALID", problem.GetProperty("code").GetString());
        Assert.Contains("ReportsToUserId", problem.GetProperty("errors").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nobody_can_be_their_own_appraiser()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users");
        var faculty = Assert.Single(users!, user => user.Email == "faculty@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Put,
            $"/api/users/{faculty.Id}",
            new
            {
                firstName = faculty.FirstName,
                middleName = faculty.MiddleName,
                lastName = faculty.LastName,
                employeeNumber = faculty.EmployeeNumber,
                department = faculty.Department,
                designation = faculty.Designation,
                phone = faculty.Phone,
                photoPath = (string?)null,
                reportsToUserId = faculty.ReportsToUserId,
                appraiserUserId = faculty.Id,
                reviewerUserId = faculty.ReviewerUserId,
                assignedFormKey = faculty.AssignedFormKey,
                markingDataPath = (string?)null,
                isActive = true,
                roles = FacultyRole
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Contains("AppraiserUserId", problem.GetProperty("errors").GetRawText(), StringComparison.Ordinal);    }

    [Fact]
    public async Task Stats_are_restricted_to_the_oversight_roles()
    {
        using var client = factory.CreateClient();
        var facultyToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var forbidden = await TestApi.SendAsync(client, facultyToken, HttpMethod.Get, "/api/users/stats");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var hrToken = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        var stats = await TestApi.GetAsync<StatsDto>(client, hrToken, "/api/users/stats");

        Assert.NotNull(stats);
        Assert.Equal(SeedData.Users.Count, stats.Total);

        // The six demo accounts sit alongside the bulk population, so Faculty, Hr, Administrator and
        // ViceChancellor each carry one extra.
        Assert.Equal(101, stats.ByRole["Faculty"]);
        Assert.Equal(50, stats.ByRole["Appraiser"]);
        Assert.Equal(10, stats.ByRole["Reviewer"]);
        Assert.Equal(10, stats.ByRole["Hr"]);
        Assert.Equal(2, stats.ByRole["Administrator"]);
        Assert.Equal(3, stats.ByRole["ViceChancellor"]);
    }

    [Fact]
    public async Task A_reviewer_and_a_vice_chancellor_can_read_the_stats()
    {
        using var client = factory.CreateClient();

        foreach (var email in new[] { "reviewer1@pms.local", "vc1@pms.local" })
        {
            var token = await TestApi.SignInAsync(factory, client, email);

            using var response = await TestApi.SendAsync(client, token, HttpMethod.Get, "/api/users/stats");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task An_appraiser_sees_every_subordinate_through_me_team()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "appraiser1@pms.local");

        var team = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users/me/team");

        Assert.NotNull(team);
        Assert.Equal(2, team.Length);
        Assert.All(team, member => Assert.Equal("Faculty", Assert.Single(member.Roles)));
        Assert.All(team, member => Assert.NotNull(member.ReportsToUserId));
        Assert.Single(team.Select(member => member.ReportsToUserId).Distinct());
    }

    [Fact]
    public async Task A_reviewer_sees_the_whole_branch_below_them()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "reviewer1@pms.local");

        var team = await TestApi.GetAsync<UserDto[]>(client, token, "/api/users/me/team");

        Assert.NotNull(team);

        // Five appraisers, each with two faculty.
        Assert.Equal(15, team.Length);
        Assert.Equal(5, team.Count(member => member.Roles.Contains("Appraiser", StringComparer.Ordinal)));
        Assert.Equal(10, team.Count(member => member.Roles.Contains("Faculty", StringComparer.Ordinal)));
    }

    [Fact]
    public async Task Me_returns_the_callers_own_profile()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty1@pms.local");

        var me = await TestApi.GetAsync<UserDto>(client, token, "/api/users/me");

        Assert.NotNull(me);
        Assert.Equal("faculty1@pms.local", me.Email);
        Assert.Equal("SMU-FA001", me.EmployeeNumber);
        Assert.Equal("appraisal-teaching-only", me.AssignedFormKey);
    }

    [Fact]
    public async Task The_role_catalogue_lists_every_known_role()    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var roles = await TestApi.GetAsync<string[]>(client, token, "/api/users/roles");

        Assert.NotNull(roles);
        Assert.Contains("Faculty", roles);
        Assert.Contains("Appraiser", roles);
        Assert.Contains("Reviewer", roles);
        Assert.Contains("Hod", roles);
        Assert.Contains("Dean", roles);
        Assert.Contains("Hr", roles);
        Assert.Contains("ViceChancellor", roles);
        Assert.Contains("Administrator", roles);
    }

    private static object NewUser(string email, string employeeNumber) => new
    {
        email,
        firstName = "New",
        middleName = (string?)null,
        lastName = "Hire",
        employeeNumber,
        department = "Computer Science",
        designation = "Lecturer",
        phone = "+91 90000 00000",
        photoPath = (string?)null,
        reportsToUserId = (Guid?)null,
        appraiserUserId = (Guid?)null,
        reviewerUserId = (Guid?)null,
        assignedFormKey = (string?)null,
        markingDataPath = (string?)null,
        isActive = true,
        roles = FacultyRole
    };

    private sealed record UserDto(
        Guid Id,
        string Email,
        string DisplayName,
        string FirstName,
        string MiddleName,
        string LastName,
        string FullName,
        string EmployeeNumber,
        string Department,
        string Designation,
        string Phone,
        string? PhotoPath,
        Guid? ReportsToUserId,
        Guid? AppraiserUserId,
        Guid? ReviewerUserId,
        string? AssignedFormKey,
        string? MarkingDataPath,
        bool IsActive,
        string[] Roles);

    private sealed record OrgNodeDto(
        Guid Id,
        string FullName,
        string Email,
        string Designation,
        string Department,
        string[] Roles,
        OrgNodeDto[] Reports);

    private sealed record StatsDto(
        int Total,
        int Active,
        int Inactive,
        int WithManager,
        int WithoutManager,
        int EmailVerified,
        int NeverSignedIn,
        Dictionary<string, int> ByRole,
        Dictionary<string, int> ByDepartment);
}
