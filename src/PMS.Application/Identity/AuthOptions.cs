namespace PMS.Application.Identity;

/// <summary>
/// Token, link and session lifetimes. Bound from the <c>Auth</c> configuration section so the values can
/// be tightened in production without a code change.
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Lifetime of the bearer access token. Short by design; refresh rotates it.</summary>
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Lifetime of a single refresh token.</summary>
    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Absolute lifetime of a session, regardless of how often it is refreshed.</summary>
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromDays(7);

    /// <summary>How long a sign-in link stays valid. Short, because it grants a session on its own.</summary>
    public TimeSpan LoginLinkLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Frontend route the emailed link points at. The page reads <c>token</c> from the query string and
    /// posts it to <c>/api/auth/email/verify</c>, so the token never reaches the API as a GET.
    /// </summary>
    public string MagicLinkBaseUrl { get; set; } = "http://localhost:5173/auth/verify";

    /// <summary>
    /// When set, sign-in links are only issued for these domains. Empty means any provisioned account.
    /// </summary>
    public IReadOnlyList<string> AllowedEmailDomains { get; set; } = [];
}
