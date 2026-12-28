using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers bulk form assignment and the initials the directory derives for an avatar. Assignment is the
/// only way to put a form on thousands of profiles without editing each one.
/// </summary>
public sealed class UserFormAssignmentTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Assignment_requires_the_administrator_role()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "hr@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users/assign-form",
            new { formKey = "ncap001", mapperCode = "NCAP001" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assignment_needs_a_form()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            "/api/users/assign-form",
            new { mapperCode = "NCAP001" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Assignment_by_mapper_code_sets_both_the_key_and_the_template_id()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "ncap004");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { templateId, formKey = "ncap004", mapperCode = "NCAP001" });

        Assert.NotNull(result);
        Assert.True(result.Matched > 0);
        Assert.True(result.Assigned > 0);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var mapped = users.Where(user => user.MapperCode == "NCAP001").ToArray();

        Assert.NotEmpty(mapped);
        Assert.All(mapped, user =>
        {
            Assert.Equal("ncap004", user.AssignedFormKey);
            Assert.Equal(templateId, user.AssignedFormTemplateId);
        });
    }

    [Fact]
    public async Task A_second_identical_assignment_changes_nothing()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "cap002");

        var body = new { templateId, formKey = "cap002", mapperCode = "NCAP001" };

        var first = await TestApi.PostAsync<AssignDto>(client, token, "/api/users/assign-form", body);

        Assert.NotNull(first);
        Assert.True(first.Assigned > 0);

        var second = await TestApi.PostAsync<AssignDto>(client, token, "/api/users/assign-form", body);

        Assert.NotNull(second);
        Assert.Equal(0, second.Assigned);
        Assert.Equal(first.Matched, second.Unchanged);
    }

    [Fact]
    public async Task Assignment_can_target_explicit_ids()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");
        var templateId = await TemplateIdAsync(client, token, "cap002");

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var target = users.First(user => user.Email == "faculty@pms.local");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { templateId, formKey = "cap002", userIds = new[] { target.Id } });

        Assert.NotNull(result);
        Assert.Equal(1, result.Matched);
        Assert.Equal(1, result.Assigned);

        var updated = await TestApi.GetAsync<UserDto>(client, token, $"/api/users/{target.Id}");

        Assert.NotNull(updated);
        Assert.Equal(templateId, updated.AssignedFormTemplateId);
    }

    [Fact]
    public async Task A_filter_that_matches_nobody_reports_zero()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var result = await TestApi.PostAsync<AssignDto>(
            client,
            token,
            "/api/users/assign-form",
            new { formKey = "ncap001", department = "No Such Department" });

        Assert.NotNull(result);
        Assert.Equal(0, result.Matched);
        Assert.Equal(0, result.Assigned);
    }

    [Fact]
    public async Task The_directory_derives_initials_from_the_name()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var faculty = users.First(user => user.Email == "faculty@pms.local");

        // Pema T Lepcha -> PL
        Assert.Equal("PL", faculty.Initials);

        var vc = users.First(user => user.Email == "vc@pms.local");

        Assert.False(string.IsNullOrWhiteSpace(vc.Initials));
        Assert.True(vc.Initials.Length <= 2);
    }

    private static async Task<Guid> TemplateIdAsync(HttpClient client, string token, string key)
    {
        var templates = await TestApi.GetAsync<IReadOnlyList<TemplateDto>>(
            client,
            token,
            "/api/forms/templates");

        Assert.NotNull(templates);

        var template = templates.FirstOrDefault(item => item.Key == key);

        Assert.NotNull(template);

        return template.Id;
    }

    private sealed record TemplateDto(Guid Id, string Key, string Title);

    [Fact]
    public async Task A_bulk_csv_sheet_assigns_each_person_by_mapper_code()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv = "email,mapperCode,formKey\nfaculty1@pms.local,NCAP002,ncap002\nfaculty2@pms.local,CAP003,cap003\n";

        using var response = await PostSheetAsync(
            client,
            token,
            "assignments.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<BulkAssignDto>();

        Assert.NotNull(result);
        Assert.Equal(2, result.Assigned);
        Assert.Equal(2, result.Matched);
        Assert.Empty(result.Failures);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        var first = users.Single(user => user.Email == "faculty1@pms.local");

        Assert.Equal("ncap002", first.AssignedFormKey);
        Assert.Equal("NCAP002", first.MapperCode);

        var second = users.Single(user => user.Email == "faculty2@pms.local");

        Assert.Equal("cap003", second.AssignedFormKey);
        Assert.Equal("CAP003", second.MapperCode);
    }

    [Fact]
    public async Task A_bulk_xlsx_sheet_assigns_each_person_by_mapper_code()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var sheet = Xlsx(
            ["email", "mapperCode", "formKey"],
            ["faculty3@pms.local", "CAP001", "cap001"],
            ["faculty4@pms.local", "NCAP003", "ncap003"]);

        using var response = await PostSheetAsync(client, token, "assignments.xlsx", sheet);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<BulkAssignDto>();

        Assert.NotNull(result);
        Assert.Equal(2, result.Assigned);
        Assert.Equal(2, result.Matched);
        Assert.Empty(result.Failures);

        var users = await TestApi.GetAsync<IReadOnlyList<UserDto>>(client, token, "/api/users");

        Assert.NotNull(users);

        Assert.Equal("cap001", users.Single(user => user.Email == "faculty3@pms.local").AssignedFormKey);
        Assert.Equal("ncap003", users.Single(user => user.Email == "faculty4@pms.local").AssignedFormKey);
    }

    [Fact]
    public async Task A_bulk_sheet_reports_the_rows_it_cannot_apply()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var csv =
            "email,mapperCode,formKey\n" +
            "nobody@pms.local,NCAP001,ncap001\n" +
            "faculty5@pms.local,NCAP001,no-such-form\n" +
            "faculty6@pms.local,NCAP001,ncap001\n";

        using var response = await PostSheetAsync(
            client,
            token,
            "assignments.csv",
            System.Text.Encoding.UTF8.GetBytes(csv));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<BulkAssignDto>();

        Assert.NotNull(result);
        Assert.Equal(1, result.Assigned);
        Assert.Equal(1, result.Matched);
        Assert.Equal(2, result.Failures.Count);
        Assert.Contains(result.Failures, failure => failure.Row == 2 && failure.Email == "nobody@pms.local");
        Assert.Contains(result.Failures, failure => failure.Row == 3 && failure.Email == "faculty5@pms.local");
    }

    [Fact]
    public async Task A_sheet_without_the_required_columns_is_refused()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var response = await PostSheetAsync(
            client,
            token,
            "assignments.csv",
            System.Text.Encoding.UTF8.GetBytes("email,formKey\nfaculty7@pms.local,ncap001\n"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_assignment_template_downloads_as_csv()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/assign-form/template");

        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();

        Assert.StartsWith("email,mapperCode,formKey", body, StringComparison.Ordinal);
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

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/assign-form/bulk")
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

    private sealed record AssignDto(int Assigned, int Unchanged, int Matched);

    private sealed record BulkAssignFailureDto(int Row, string Email, string Reason);

    private sealed record BulkAssignDto(
        int Assigned,
        int Unchanged,
        int Matched,
        IReadOnlyList<BulkAssignFailureDto> Failures);

    private sealed record UserDto(
        Guid Id,
        string Email,
        string FullName,
        string Initials,
        string? AssignedFormKey,
        Guid? AssignedFormTemplateId,
        string? MapperCode,
        IReadOnlyList<string> Roles);
}
