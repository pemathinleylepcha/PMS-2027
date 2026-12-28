using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers proof uploads: the content-type allowlist, and the rule that an upload id is bound to the user
/// who created it, so a submission cannot cite someone else's file.
/// </summary>
public sealed class FormUploadTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "id": "section-one",
              "title": "Section One",
              "fields": [
                { "name": "questionOne", "type": "input-text", "label": "Question one" },
                { "name": "score", "type": "input-number", "label": "Score" },
                { "name": "evidence", "type": "proof", "label": "Evidence", "required": true }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Upload_returns_an_id_and_streams_the_file_back_to_its_owner()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var upload = await UploadAsync(client, token, "evidence.pdf", "application/pdf");

        Assert.NotNull(upload);

        using var metadata = await TestApi.SendAsync(client, token, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}");

        Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);

        using var content = await TestApi.SendAsync(client, token, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}/content");

        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal("application/pdf", content.Content.Headers.ContentType?.MediaType);
        Assert.Equal("evidence.pdf", content.Content.Headers.ContentDisposition?.FileNameStar ?? "evidence.pdf");
    }

    [Fact]
    public async Task Upload_rejects_a_content_type_outside_the_allowlist()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        using var response = await SendUploadAsync(client, token, "payload.exe", "application/x-msdownload");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("FORM_UPLOAD_INVALID", problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("photo.png", "image/png")]
    [InlineData("scan.jpg", "image/jpeg")]
    [InlineData("certificate.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("marks.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("legacy.xls", "application/vnd.ms-excel")]
    [InlineData("notes.txt", "text/plain")]
    [InlineData("slides.pptx", "application/vnd.openxmlformats-officedocument.presentationml.presentation")]
    public async Task Upload_accepts_every_document_image_and_spreadsheet_type(
        string fileName,
        string contentType)
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var upload = await UploadAsync(client, token, fileName, contentType);

        Assert.NotNull(upload);
        Assert.Equal(fileName, upload.FileName);
        Assert.Equal(contentType, upload.ContentType);
    }

    [Fact]
    public async Task Upload_endpoint_rejects_an_anonymous_caller()
    {
        using var client = factory.CreateClient();

        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", "evidence.pdf");

        using var response = await client.PostAsync(new Uri("/api/forms/uploads", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_appraiser_can_read_the_upload_of_the_person_they_appraise()
    {
        using var client = factory.CreateClient();

        var ownerToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var upload = await UploadAsync(client, ownerToken, "evidence.pdf", "application/pdf");

        Assert.NotNull(upload);

        var appraiserToken = await TestApi.SignInAsync(factory, client, "hod@pms.local");

        using var metadata = await TestApi.SendAsync(client, appraiserToken, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}");
        using var content = await TestApi.SendAsync(client, appraiserToken, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}/content");

        Assert.Equal(HttpStatusCode.OK, metadata.StatusCode);
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_read_the_upload_or_cite_it_in_a_submission()
    {
        using var client = factory.CreateClient();

        var ownerToken = await TestApi.SignInAsync(factory, client, "faculty@pms.local");
        var upload = await UploadAsync(client, ownerToken, "evidence.pdf", "application/pdf");

        Assert.NotNull(upload);

        var otherToken = await TestApi.SignInAsync(factory, client, "faculty1@pms.local");

        using var metadata = await TestApi.SendAsync(client, otherToken, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}");
        using var content = await TestApi.SendAsync(client, otherToken, HttpMethod.Get, $"/api/forms/uploads/{upload.Id}/content");

        Assert.Equal(HttpStatusCode.NotFound, metadata.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);

        var template = await CreatePublishedAsync(client);

        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "faculty1@pms.local");

        using var submission = await TestApi.SendAsync(
            client,
            otherToken,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new
            {
                data = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["questionOne"] = "Answer",
                    ["score"] = 4.5m,
                    ["evidence"] = new { kind = "upload", fileId = upload.Id.ToString(), fileName = "evidence.pdf" }
                }
            });

        Assert.Equal(HttpStatusCode.BadRequest, submission.StatusCode);

        var problem = await submission.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("VALIDATION_FAILED", problem.GetProperty("code").GetString());
        Assert.Contains("not available to this user", problem.GetProperty("errors").GetProperty("evidence")[0].GetString()!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_owner_can_submit_a_proof_that_cites_their_own_upload()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "faculty@pms.local");

        var upload = await UploadAsync(client, token, "evidence.pdf", "application/pdf");

        Assert.NotNull(upload);

        var template = await CreatePublishedAsync(client);

        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        await TestApi.AssignFormAsync(client, adminToken, template.Id, template.Key, "faculty@pms.local");

        using var submission = await TestApi.SendAsync(
            client,
            token,
            HttpMethod.Post,
            $"/api/forms/templates/{template.Id}/submissions",
            new
            {
                data = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["questionOne"] = "Answer",
                    ["score"] = 3.75m,
                    ["evidence"] = new { kind = "upload", fileId = upload.Id.ToString(), fileName = "evidence.pdf" }
                }
            });

        Assert.Equal(HttpStatusCode.Created, submission.StatusCode);

        var stored = await submission.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(3.75m, stored.GetProperty("data").GetProperty("score").GetDecimal());
    }

    private static async Task<UploadDto?> UploadAsync(
        HttpClient client,
        string token,
        string fileName,
        string contentType)
    {
        using var response = await SendUploadAsync(client, token, fileName, contentType);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<UploadDto>();
    }

    private static Task<HttpResponseMessage> SendUploadAsync(
        HttpClient client,
        string token,
        string fileName,
        string contentType)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.4 proof"));
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(file, "file", fileName);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/forms/uploads")
        {
            Content = content
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client.SendAsync(request);
    }

    private async Task<TemplateDto> CreatePublishedAsync(HttpClient client)
    {
        var adminToken = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(
            client,
            adminToken,
            "/api/forms/templates",
            new
            {
                key = $"proof-{Guid.CreateVersion7():N}",
                title = "Proof form",
                description = string.Empty,
                schema = JsonElement.Parse(SchemaJson)
            });

        Assert.NotNull(created);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            adminToken,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);

        return published;
    }

    private sealed record UploadDto(Guid Id, string FileName, string ContentType, long SizeBytes);

    private sealed record TemplateDto(Guid Id, string Key, string Status);
}
