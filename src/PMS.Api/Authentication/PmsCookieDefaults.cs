namespace PMS.Api.Authentication;

/// <summary>
/// The cookie scheme the server-rendered pages use. It is registered alongside bearer authentication
/// but is never the default scheme: a browser navigation cannot send a bearer token, while an API call
/// must keep answering 401 rather than redirecting to a sign-in page.
/// </summary>
public static class PmsCookieDefaults
{
    /// <summary>Scheme name referenced by <c>[Authorize(AuthenticationSchemes = ...)]</c>.</summary>
    public const string Scheme = "PmsCookie";

    /// <summary>Name of the authentication cookie. HttpOnly, so script cannot read it.</summary>
    public const string CookieName = "pms.auth";

    /// <summary>Where an unauthenticated browser is sent. Also the page that starts a sign-in.</summary>
    public const string SignInPath = "/forms/sign-in";

    /// <summary>Where the emailed link lands so the browser can exchange it for a cookie.</summary>
    public const string CompletePath = "/forms/sign-in/complete";

    /// <summary>Sign-out endpoint. POST only, so a link cannot end a session.</summary>
    public const string SignOutPath = "/forms/sign-out";
}
