using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace PMS.IntegrationTests;

/// <summary>Shared plumbing for the API tests: passwordless sign-in and bearer-token requests.</summary>
internal static class TestApi
{
    public static async Task<string> SignInAsync(PmsApiFactory factory, HttpClient client, string email)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(client);

        using var start = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/start", UriKind.Relative),
            new { email });

        start.EnsureSuccessStatusCode();

        var sent = factory.Emails.LastFor(email);

        Assert.NotNull(sent);

        const string marker = "token=";
        var index = sent.PlainTextBody.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"No token in the sign-in link: {sent.PlainTextBody}");

        var token = Uri.UnescapeDataString(
            sent.PlainTextBody[(index + marker.Length)..].Split('\n', '\r')[0].Trim());

        using var verify = await client.PostAsJsonAsync(
            new Uri("/api/auth/email/verify", UriKind.Relative),
            new { token });

        verify.EnsureSuccessStatusCode();

        var body = await verify.Content.ReadFromJsonAsync<LoginDto>();

        Assert.NotNull(body);

        return body.Tokens.AccessToken;
    }

    public static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string token,
        HttpMethod method,
        string path,
        object? body = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    public static async Task<T?> GetAsync<T>(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    public static async Task<T?> PostAsync<T>(HttpClient client, string token, string path, object? body = null)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, body);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    public static async Task<T?> PutAsync<T>(HttpClient client, string token, string path, object body)
    {
        using var response = await SendAsync(client, token, HttpMethod.Put, path, body);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<T>();
    }

    /// <summary>
    /// Assigns <paramref name="templateId"/> to the person with <paramref name="email"/>, so a test can
    /// submit it. A person is assigned a form rather than choosing one, so a submission of an unassigned
    /// form is refused.
    /// </summary>
    public static async Task AssignFormAsync(
        HttpClient client,
        string adminToken,
        Guid templateId,
        string formKey,
        string email)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var users = await SendAsync(client, adminToken, HttpMethod.Get, "/api/users");
        users.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await users.Content.ReadAsStringAsync());

        var id = document.RootElement
            .EnumerateArray()
            .First(user => string.Equals(
                user.GetProperty("email").GetString(),
                email,
                StringComparison.OrdinalIgnoreCase))
            .GetProperty("id")
            .GetGuid();

        var userIds = new[] { id };

        using var response = await SendAsync(
            client,
            adminToken,
            HttpMethod.Post,
            "/api/users/assign-form",
            new { templateId, formKey, userIds });

        response.EnsureSuccessStatusCode();
    }

    internal sealed record LoginDto(LoginTokensDto Tokens);

    internal sealed record LoginTokensDto(string AccessToken);
}
