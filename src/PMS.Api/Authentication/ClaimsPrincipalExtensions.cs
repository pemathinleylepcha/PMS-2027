using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace PMS.Api.Authentication;

/// <summary>
/// Reads the claims this platform issues. Returns <see langword="null"/> rather than throwing so a
/// malformed token becomes a 401 instead of a 500.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return ParseGuid(principal.FindFirstValue(JwtRegisteredClaimNames.Sub));
    }

    public static Guid? GetSessionId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return ParseGuid(principal.FindFirstValue("sid"));
    }

    /// <summary>The verified address carried by the token, or <see langword="null"/> when absent.</summary>
    public static string? GetEmail(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        return principal.FindFirstValue(JwtRegisteredClaimNames.Email);
    }

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;
}
