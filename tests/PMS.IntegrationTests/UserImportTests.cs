using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the user import sheet, which is how the directory is filled once the demo seed is no longer
/// used. A person is matched by email, so the same sheet can be run again without duplicating anybody.
/// </summary>
public sealed class UserImportTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Import_requires_the_administrator_role()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        using var response = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes("email,firstName,lastName\nimport-denied@example.test,A,B\n"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_csv_sheet_creates_people_with_roles_and_links()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv =
            "email,firstName,middleName,lastName,employeeNumber,department,designation,phone,roles,mapperCode,assignedFormKey,appraiserEmail,reviewerEmail,reportsToEmail,isActive\n" +
            "import-lead@example.test,Leena,,Rao,SMU-IMP-001,Anatomy,Professor,+91 9000000010,Faculty;Hod,NCAP002,ncap002,,dean@pms.local,,\n" +
            "import-member@example.test,Mohan,K,Das,SMU-IMP-002,Anatomy,Assistant Professor,,Faculty,NCAP001,ncap001,import-lead@example.test,dean@pms.local,import-lead@example.test,true\n";

        using var response = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(result);
        Assert.Equal(2, result.Created);
        Assert.Equal(0, result.Updated);
        Assert.Empty(result.Failures);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var lead = users.Single(user => user.Email == "import-lead@example.test");

        Assert.Equal("Leena Rao", lead.FullName);
        Assert.Equal("SMU-IMP-001", lead.EmployeeNumber);
        Assert.Equal("NCAP002", lead.MapperCode);
        Assert.Equal("ncap002", lead.AssignedFormKey);
        Assert.Contains("Hod", lead.Roles);
        Assert.True(lead.IsActive);

        var member = users.Single(user => user.Email == "import-member@example.test");

        Assert.Equal(lead.Id, member.AppraiserUserId);
        Assert.Equal(lead.Id, member.ReportsToUserId);
        Assert.NotNull(member.ReviewerUserId);
    }

    [Fact]
    public async Task Re_running_the_same_sheet_changes_nothing()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv =
            "email,firstName,lastName,department,roles,mapperCode\n" +
            "import-repeat@example.test,Ravi,Kumar,Physiology,Faculty,NCAP001\n";

        using var first = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var created = await first.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(created);
        Assert.Equal(1, created.Created);

        using var second = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var again = await second.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(again);
        Assert.Equal(0, again.Created);
        Assert.Equal(0, again.Updated);
        Assert.Equal(1, again.Unchanged);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);
        Assert.Single(users, user => user.Email == "import-repeat@example.test");
    }

    [Fact]
    public async Task Import_updates_an_existing_person()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv =
            "email,firstName,lastName,department,designation,roles,mapperCode\n" +
            "faculty@pms.local,Faculty,Member,Community Medicine,Associate Professor,Faculty,CAP003\n";

        using var response = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(result);
        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Updated);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var updated = users.Single(user => user.Email == "faculty@pms.local");

        Assert.Equal("Community Medicine", updated.Department);
        Assert.Equal("Associate Professor", updated.Designation);
        Assert.Equal("CAP003", updated.MapperCode);
    }

    [Fact]
    public async Task An_xlsx_sheet_imports_the_same_way()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var sheet = Xlsx(
            ["email", "firstName", "lastName", "roles", "mapperCode"],
            ["import-xlsx-one@example.test", "Nita", "Sen", "Faculty", "NCAP004"],
            ["import-xlsx-two@example.test", "Om", "Pradhan", "Faculty;Reviewer", "CAP005"]);

        using var response = await PostSheetAsync(client, token, "users.xlsx", sheet);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(result);
        Assert.Equal(2, result.Created);
        Assert.Empty(result.Failures);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        Assert.Equal("NCAP004", users.Single(user => user.Email == "import-xlsx-one@example.test").MapperCode);
        Assert.Contains("Reviewer", users.Single(user => user.Email == "import-xlsx-two@example.test").Roles);
    }

    [Fact]
    public async Task Refused_rows_are_reported_and_the_rest_apply()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv =
            "email,firstName,lastName,employeeNumber,roles\n" +
            "not-an-email,Ada,Lovelace,SMU-IMP-900,Faculty\n" +
            "import-bad-role@example.test,Bea,Nair,SMU-IMP-901,Wizard\n" +
            "import-clash@example.test,Cara,Pillai,SMU-FA001,Faculty\n" +
            "import-good@example.test,Dev,Mitra,SMU-IMP-902,Faculty\n";

        using var response = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ImportDto>();

        Assert.NotNull(result);
        Assert.Equal(1, result.Created);
        Assert.Equal(3, result.Failures.Count);
        Assert.Contains(result.Failures, failure => failure.Row == 2);
        Assert.Contains(result.Failures, failure => failure.Row == 3);
        Assert.Contains(result.Failures, failure => failure.Row == 4);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);
        Assert.Contains(users, user => user.Email == "import-good@example.test");
        Assert.DoesNotContain(users, user => user.Email == "import-bad-role@example.test");
    }

    [Fact]
    public async Task A_sheet_missing_a_required_column_is_refused()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await PostSheetAsync(
            client,
            token,
            "users.csv",
            System.Text.Encoding.UTF8.GetBytes("email,firstName\nimport-nolast@example.test,Ada\n"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_import_template_downloads_as_csv()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/import/template");

        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();

        Assert.StartsWith("email,firstName,middleName,lastName", body, StringComparison.Ordinal);
        Assert.Contains("mapperCode", body, StringComparison.Ordinal);
    }

    private static async Task<HttpResponseMessage> PostSheetAsync(
        HttpClient client,
        string token,
        string fileName,
        byte[] bytes)
    {
        using var content = new MultipartFormDataContent();
        using var file = new ByteArrayContent(bytes);

        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        content.Add(file, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/import/bulk")
        {
            Content = content
        };

        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request);
    }

    /// <summary>
    /// Builds a minimal single-sheet workbook with inline strings, which is all the reader needs: the
    /// worksheet part plus one row per line.
    /// </summary>
    private static byte[] Xlsx(params string[][] rows)
    {
        using var buffer = new MemoryStream();

        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("xl/worksheets/sheet1.xml");
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);

            writer.Write(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");

            for (var row = 0; row < rows.Length; row++)
            {
                writer.Write($"<row r=\"{row + 1}\">");

                for (var column = 0; column < rows[row].Length; column++)
                {
                    var reference = $"{(char)('A' + column)}{row + 1}";
                    writer.Write(
                        $"<c r=\"{reference}\" t=\"inlineStr\"><is><t>{rows[row][column]}</t></is></c>");
                }

                writer.Write("</row>");
            }

            writer.Write("</sheetData></worksheet>");
        }

        return buffer.ToArray();
    }

    private sealed record ImportFailureDto(int Row, string Email, string Reason);

    private sealed record ImportDto(
        int Created,
        int Updated,
        int Unchanged,
        IReadOnlyList<ImportFailureDto> Failures);

    private sealed record UserDto(
        Guid Id,
        string Email,
        string FullName,
        string EmployeeNumber,
        string Department,
        string Designation,
        string? AssignedFormKey,
        string? MapperCode,
        Guid? ReportsToUserId,
        Guid? AppraiserUserId,
        Guid? ReviewerUserId,
        bool IsActive,
        IReadOnlyList<string> Roles);
}
