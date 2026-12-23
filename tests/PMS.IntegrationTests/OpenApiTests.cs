using System.Net;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>
/// Pins the OpenAPI document that Scalar renders: identity, bearer scheme, tag descriptions, and a tag
/// plus summary on every operation. Without these the reference page still loads, but it is a bare list
/// of paths with no explanation and no Authorize button.
/// </summary>
public sealed class OpenApiTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private static readonly string[] ExpectedTags = ["Auth", "Forms", "System", "Administration"];

    private static readonly string[] HttpMethods =
        ["get", "post", "put", "patch", "delete", "head", "options", "trace"];

    [Fact]
    public async Task Document_describes_the_api_and_its_bearer_scheme()
    {
        using var document = await GetDocumentAsync();
        var root = document.RootElement;

        var info = root.GetProperty("info");

        Assert.Equal("PMS-2027 API", info.GetProperty("title").GetString());
        Assert.Contains("passwordless", info.GetProperty("description").GetString()!, StringComparison.OrdinalIgnoreCase);

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");

        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        Assert.Equal("JWT", scheme.GetProperty("bearerFormat").GetString());
    }

    [Fact]
    public async Task Every_declared_tag_has_a_description()
    {
        using var document = await GetDocumentAsync();

        var tags = document.RootElement.GetProperty("tags").EnumerateArray().ToArray();

        Assert.Equal(ExpectedTags.Length, tags.Length);

        foreach (var expected in ExpectedTags)
        {
            var tag = Assert.Single(tags, candidate =>
                string.Equals(candidate.GetProperty("name").GetString(), expected, StringComparison.Ordinal));

            Assert.False(string.IsNullOrWhiteSpace(tag.GetProperty("description").GetString()));
        }
    }

    [Fact]
    public async Task Every_operation_has_a_tag_and_a_summary()
    {
        using var document = await GetDocumentAsync();

        var operations = Operations(document.RootElement).ToArray();

        Assert.NotEmpty(operations);

        foreach (var (path, method, operation) in operations)
        {
            var tags = operation.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).ToArray();

            Assert.True(tags.Length > 0, $"{method.ToUpperInvariant()} {path} has no tag.");
            Assert.False(
                string.IsNullOrWhiteSpace(operation.GetProperty("summary").GetString()),
                $"{method.ToUpperInvariant()} {path} has no summary.");
        }
    }

    [Fact]
    public async Task Secured_operations_reference_the_bearer_scheme_and_anonymous_ones_do_not()
    {
        using var document = await GetDocumentAsync();
        var root = document.RootElement;

        var secured = root.GetProperty("paths").GetProperty("/api/forms/templates").GetProperty("get");
        var anonymous = root.GetProperty("paths").GetProperty("/api/auth/email/start").GetProperty("post");

        Assert.True(HasBearerRequirement(secured), "GET /api/forms/templates should require a token.");
        Assert.False(HasBearerRequirement(anonymous), "POST /api/auth/email/start should stay anonymous.");
    }

    private static bool HasBearerRequirement(JsonElement operation) =>
        operation.TryGetProperty("security", out var security)
        && security.ValueKind == JsonValueKind.Array
        && security.EnumerateArray().Any(requirement => requirement.TryGetProperty("Bearer", out _));

    private static IEnumerable<(string Path, string Method, JsonElement Operation)> Operations(JsonElement root)
    {
        foreach (var path in root.GetProperty("paths").EnumerateObject())
        {
            foreach (var member in path.Value.EnumerateObject())
            {
                if (HttpMethods.Contains(member.Name, StringComparer.Ordinal))
                {
                    yield return (path.Name, member.Name, member.Value);
                }
            }
        }
    }

    private async Task<JsonDocument> GetDocumentAsync()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        return JsonDocument.Parse(json);
    }
}
