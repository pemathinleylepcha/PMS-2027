using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using PMS.Application.Identity;

namespace PMS.Api.Authentication;

/// <summary>
/// Builds the cookie principal with the same claim names the bearer token uses, so
/// <see cref="ClaimsPrincipalExtensions"/> reads either kind of principal unchanged. Shared by the
/// server-rendered sign-in page and the JSON verify endpoint, so one emailed link authenticates both.
/// </summary>
public static class PmsCookiePrincipal
{
    public static ClaimsPrincipal Create(AuthenticatedUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.DisplayName),
            new("sid", user.SessionId.ToString())
        };

        claims.AddRange(user.Roles.Select(role => new Claim("role", role)));

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, PmsCookieDefaults.Scheme, "name", "role"));
    }
}
