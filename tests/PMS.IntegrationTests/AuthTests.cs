using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;

namespace PMS.IntegrationTests;

/// <summary>
/// End-to-end coverage of the passwordless authentication surface: link request, link exchange, bearer
/// enforcement, refresh rotation, reuse detection, logout and session listing.
/// </summary>
public sealed class AuthTests(PmsApiFactory factory)
    : IClassFixture<PmsApiFactory>
{
    [Fact]
    public async Task Start_email_login_returns_202_for_a_provisioned_address()
    {
        using var client = factory.CreateClient();

        using var response = await StartAsync(client, "faculty@pms.local");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Start_email_login_returns_202_for_an_unknown_address()
    {
        using var client = factory.CreateClient();

        using var response = await StartAsync(client, "nobody@pms.local");

        // Same status and body as a provisioned address: the endpoint must not enumerate accounts.
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Verify_with_an_unknown_token_returns_401()
    {
        using var client = factory.CreateClient();

        using var response = await VerifyAsync(client, "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("InvalidToken", await ReadCodeAsync(response));
    }

    [Fact]
    public async Task Verify_with_a_consumed_link_returns_401()
    {
        using var client = factory.CreateClient();
        var token = await RequestLinkAsync(client, "hod@pms.local");

        using var first = await VerifyAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await VerifyAsync(client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal("TokenRevoked", await ReadCodeAsync(second));
    }

    [Fact]
    public async Task Verify_returns_tokens_and_roles()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "faculty@pms.local");

        Assert.False(string.IsNullOrWhiteSpace(login.Tokens.AccessToken));
        Assert.Equal("Bearer", login.Tokens.TokenType);
        Assert.False(string.IsNullOrWhiteSpace(login.Tokens.RefreshToken));
        Assert.NotEqual(Guid.Empty, login.Tokens.SessionId);
        Assert.True(login.Tokens.ExpiresAt > DateTimeOffset.UtcNow);
        Assert.True(login.Tokens.RefreshTokenExpiresAt > login.Tokens.ExpiresAt);
        Assert.Equal("faculty@pms.local", login.User.Email);
        Assert.Contains("Faculty", login.User.Roles);
        Assert.Equal(login.Tokens.SessionId, login.User.SessionId);
    }

    [Fact]
    public async Task Me_without_a_bearer_token_returns_401()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/auth/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_with_a_bearer_token_returns_the_caller()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "hod@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.Tokens.AccessToken);

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var me = await response.Content.ReadFromJsonAsync<UserDto>();

        Assert.NotNull(me);
        Assert.Equal("hod@pms.local", me.Email);
        Assert.Contains("Hod", me.Roles);
        Assert.Equal(login.Tokens.SessionId, me.SessionId);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_reuse_revokes_the_session()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "dean@pms.local");

        var rotated = await RefreshAsync(client, login.Tokens.RefreshToken);

        Assert.NotEqual(login.Tokens.RefreshToken, rotated.RefreshToken);
        Assert.Equal(login.Tokens.SessionId, rotated.SessionId);

        // Presenting the consumed token again must be refused and must kill the session.
        using var reuse = await PostRefreshAsync(client, login.Tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal("TokenRevoked", await ReadCodeAsync(reuse));

        // The rotated token is now dead too, because the whole session was revoked.
        using var afterReuse = await PostRefreshAsync(client, rotated.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_session_so_refresh_fails()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "hr@pms.local");

        using var logout = await client.PostAsJsonAsync(
            new Uri("/api/auth/logout", UriKind.Relative),
            new { refreshToken = login.Tokens.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var refresh = await PostRefreshAsync(client, login.Tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Sessions_lists_the_current_session()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "vc@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/sessions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.Tokens.AccessToken);

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var sessions = await response.Content.ReadFromJsonAsync<List<SessionDto>>();

        Assert.NotNull(sessions);
        var current = Assert.Single(sessions, session => session.Id == login.Tokens.SessionId);
        Assert.True(current.IsCurrent);
    }

    [Fact]
    public async Task Logout_all_revokes_sessions_and_invalidates_the_access_token()
    {
        using var client = factory.CreateClient();
        var login = await LoginAsync(client, "admin@pms.local");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout-all");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.Tokens.AccessToken);

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<LogoutAllDto>();

        Assert.NotNull(result);
        Assert.True(result.RevokedSessions >= 1);

        // The JWT is still cryptographically valid, but its session is gone, so /me must refuse it.
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.Tokens.AccessToken);

        using var meResponse = await client.SendAsync(meRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, meResponse.StatusCode);
    }

    [Fact]
    public async Task External_login_with_an_unconfigured_provider_returns_401()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            new Uri("/api/auth/external", UriKind.Relative),
            new { provider = "google", idToken = "irrelevant" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("InvalidToken", await ReadCodeAsync(response));
    }

    private static Task<HttpResponseMessage> StartAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(new Uri("/api/auth/email/start", UriKind.Relative), new { email });

    private static Task<HttpResponseMessage> VerifyAsync(HttpClient client, string token) =>
        client.PostAsJsonAsync(new Uri("/api/auth/email/verify", UriKind.Relative), new { token });

    /// <summary>
    /// Requests a link and reads the token back from the development email sender, which is the only
    /// place the plaintext token exists. This mirrors what a user does by clicking the link.
    /// </summary>
    [Fact]
    public async Task Token_naming_one_user_with_another_users_session_is_rejected()
    {
        using var client = factory.CreateClient();
        var facultyLogin = await LoginAsync(client, "faculty@pms.local");
        var hod = await LoginAsync(client, "hod@pms.local");
        var facultySessionId = facultyLogin.Tokens.SessionId;

        // Mint a token whose subject is faculty but whose session id belongs to hod. Without a
        // session-ownership check this would be accepted and /me would answer as faculty.
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserStore>();
        var issuer = scope.ServiceProvider.GetRequiredService<IAccessTokenIssuer>();

        var faculty = await users.FindByNormalizedEmailAsync("FACULTY@PMS.LOCAL", CancellationToken.None);

        Assert.NotNull(faculty);

        // Positive control: the same issuer and the same user, but with its own session, must be
        // accepted. That proves the 401 below comes from the mismatch, not a malformed token.
        var valid = issuer.Issue(faculty, facultySessionId);

        using var validRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        validRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", valid.Value);

        using var validResponse = await client.SendAsync(validRequest);

        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);

        var forged = issuer.Issue(faculty, hod.Tokens.SessionId);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", forged.Value);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> RequestLinkAsync(HttpClient client, string email)
    {
        using var response = await StartAsync(client, email);
        response.EnsureSuccessStatusCode();

        var sent = factory.Emails.LastFor(email);

        Assert.NotNull(sent);

        var marker = "token=";
        var index = sent.PlainTextBody.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(index >= 0, $"No token in the sign-in link: {sent.PlainTextBody}");

        var line = sent.PlainTextBody[(index + marker.Length)..].Split('\n', '\r')[0].Trim();

        return Uri.UnescapeDataString(line);
    }

    private async Task<LoginResponseDto> LoginAsync(HttpClient client, string email)
    {
        var token = await RequestLinkAsync(client, email);

        using var response = await VerifyAsync(client, token);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponseDto>();

        Assert.NotNull(body);

        return body;
    }

    private static async Task<AuthTokensDto> RefreshAsync(HttpClient client, string refreshToken)
    {
        using var response = await PostRefreshAsync(client, refreshToken);

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<AuthTokensDto>();

        Assert.NotNull(body);

        return body;
    }

    private static Task<HttpResponseMessage> PostRefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync(new Uri("/api/auth/refresh", UriKind.Relative), new { refreshToken });

    private static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    private sealed record LoginResponseDto(AuthTokensDto Tokens, UserDto User);

    private sealed record AuthTokensDto(
        string AccessToken,
        string TokenType,
        DateTimeOffset ExpiresAt,
        string RefreshToken,
        DateTimeOffset RefreshTokenExpiresAt,
        Guid SessionId);

    private sealed record UserDto(
        Guid Id,
        string Email,
        string DisplayName,
        IReadOnlyList<string> Roles,
        Guid SessionId);

    private sealed record SessionDto(
        Guid Id,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastSeenAt,
        DateTimeOffset ExpiresAt,
        string? IpAddress,
        string? UserAgent,
        bool IsCurrent);

    private sealed record LogoutAllDto(int RevokedSessions);
}
