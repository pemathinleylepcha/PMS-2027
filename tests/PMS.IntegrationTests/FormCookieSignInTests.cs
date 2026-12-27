using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers the browser flow: the passwordless link is exchanged for a cookie, the cookie enables the
/// submit button, and a posted form is validated and stored by the same service the API uses.
/// </summary>
public sealed partial class FormCookieSignInTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "id": "employee-information",
              "title": "Employee Information",
              "fields": [
                { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true },
                { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
                { "name": "remarks", "type": "textarea", "label": "Remarks", "maxLength": 2000 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Sign_in_page_is_anonymous_and_asks_for_an_email()
    {
        using var client = Browser();

        using var response = await client.GetAsync(new Uri("/forms/sign-in", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("name=\"email\"", html, StringComparison.Ordinal);
        Assert.Contains("__RequestVerificationToken", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Complete_sets_a_cookie_and_returns_to_the_form()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        var token = await RequestLinkAsync(client, "admin@pms.local");

        using var complete = await client.GetAsync(
            new Uri($"/forms/sign-in/complete?token={Uri.EscapeDataString(token)}&returnUrl=/forms/{template.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, complete.StatusCode);
        Assert.Equal($"/forms/{template.Id}", complete.Headers.Location?.OriginalString);
        Assert.Contains(
            complete.Headers.GetValues("Set-Cookie"),
            cookie => cookie.StartsWith("pms.auth=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Details_enables_submit_once_signed_in()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        await SignInAsync(client, "admin@pms.local");

        using var response = await client.GetAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Matches("<button type=\"submit\"(?![^>]*disabled)", html);
    }

    [Fact]
    public async Task Submit_stores_a_submission_and_redirects_to_it()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        await SignInAsync(client, "admin@pms.local");

        var page = await client.GetStringAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));
        var antiforgery = AntiforgeryToken().Match(page).Groups[1].Value;

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = antiforgery,
            ["performanceRating"] = "3",
            ["remarks"] = "Consistent delivery"
        });

        using var submit = await client.PostAsync(new Uri($"/forms/{template.Id}", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.Redirect, submit.StatusCode);

        var location = submit.Headers.Location?.OriginalString;

        Assert.NotNull(location);
        Assert.StartsWith("/forms/submissions/", location, StringComparison.Ordinal);

        using var confirmation = await client.GetAsync(new Uri(location, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var html = await confirmation.Content.ReadAsStringAsync();

        Assert.Contains("Submission received", html, StringComparison.Ordinal);
        Assert.Contains("Consistent delivery", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submit_without_a_cookie_redirects_to_sign_in()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["performanceRating"] = "3"
        });

        using var response = await client.PostAsync(new Uri($"/forms/{template.Id}", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/forms/sign-in", response.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submit_without_antiforgery_is_rejected()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        await SignInAsync(client, "admin@pms.local");

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["performanceRating"] = "3"
        });

        using var response = await client.PostAsync(new Uri($"/forms/{template.Id}", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Submit_rejects_a_missing_required_answer_and_keeps_the_form()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        await SignInAsync(client, "admin@pms.local");

        var page = await client.GetStringAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));
        var antiforgery = AntiforgeryToken().Match(page).Groups[1].Value;

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = antiforgery,
            ["remarks"] = "No rating"
        });

        using var response = await client.PostAsync(new Uri($"/forms/{template.Id}", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("This field is required.", html, StringComparison.Ordinal);
        Assert.Contains("No rating", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Complete_rejects_an_unknown_token()
    {
        using var client = Browser();

        using var response = await client.GetAsync(
            new Uri("/forms/sign-in/complete?token=not-a-real-token", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Sign-in link not accepted", html, StringComparison.Ordinal);
        Assert.DoesNotContain("pms.auth", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_out_clears_the_cookie()
    {
        using var client = Browser();
        var template = await CreatePublishedAsync();

        await SignInAsync(client, "admin@pms.local");

        var page = await client.GetStringAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));
        var antiforgery = AntiforgeryToken().Match(page).Groups[1].Value;

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = antiforgery
        });

        using var signOut = await client.PostAsync(new Uri("/forms/sign-out", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.Redirect, signOut.StatusCode);

        using var after = await client.GetAsync(new Uri($"/forms/{template.Id}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Matches("<button type=\"submit\"[^>]*disabled", await after.Content.ReadAsStringAsync());
    }

    /// <summary>A client that keeps cookies and does not follow redirects, like a browser under test.</summary>
    private HttpClient Browser() => factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    private async Task<string> RequestLinkAsync(HttpClient client, string email)
    {
        var page = await client.GetStringAsync(new Uri("/forms/sign-in", UriKind.Relative));
        var antiforgery = AntiforgeryToken().Match(page).Groups[1].Value;

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = antiforgery,
            ["email"] = email
        });

        using var response = await client.PostAsync(new Uri("/forms/sign-in", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sent = factory.Emails.LastFor(email);

        Assert.NotNull(sent);

        const string marker = "token=";
        var index = sent.PlainTextBody.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"No token in the sign-in link: {sent.PlainTextBody}");

        return Uri.UnescapeDataString(
            sent.PlainTextBody[(index + marker.Length)..].Split('\n', '\r')[0].Trim());
    }

    private async Task SignInAsync(HttpClient client, string email)
    {
        var token = await RequestLinkAsync(client, email);

        using var complete = await client.GetAsync(
            new Uri($"/forms/sign-in/complete?token={Uri.EscapeDataString(token)}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, complete.StatusCode);
    }

    private async Task<TemplateDto> CreatePublishedAsync()
    {
        using var client = factory.CreateClient();
        var token = await TestApi.SignInAsync(factory, client, "admin@pms.local");

        var created = await TestApi.PostAsync<TemplateDto>(client, token, "/api/forms/templates", new
        {
            key = $"cookie-{Guid.CreateVersion7():N}",
            title = "Employee Review",
            description = "Cookie flow",
            schema = Parse()
        });

        Assert.NotNull(created);

        var published = await TestApi.PostAsync<TemplateDto>(
            client,
            token,
            $"/api/forms/templates/{created.Id}/publish");

        Assert.NotNull(published);

        return published;
    }

    [Fact]
    public async Task The_json_verify_endpoint_also_issues_the_cookie()
    {
        using var client = factory.CreateClient();

        using var start = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/start", UriKind.Relative),
            new { email = "admin@pms.local" });

        start.EnsureSuccessStatusCode();

        var sent = factory.Emails.LastFor("admin@pms.local");

        Assert.NotNull(sent);

        const string marker = "token=";
        var index = sent.PlainTextBody.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"No token in the sign-in link: {sent.PlainTextBody}");

        var token = Uri.UnescapeDataString(
            sent.PlainTextBody[(index + marker.Length)..].Split('\n', '\r')[0].Trim());

        using var verify = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/verify", UriKind.Relative),
            new { token });

        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        // No bearer token on this call: the cookie the verify response set has to carry it.
        using var me = await client.GetAsync(new Uri("/api/auth/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        var body = await me.Content.ReadAsStringAsync();

        Assert.Contains("admin@pms.local", body, StringComparison.Ordinal);
    }

    private static JsonElement Parse()
    {
        using var document = JsonDocument.Parse(SchemaJson);

        return document.RootElement.Clone();
    }

    [GeneratedRegex("__RequestVerificationToken[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    private sealed record TemplateDto(Guid Id, string Title, string Status);
}
