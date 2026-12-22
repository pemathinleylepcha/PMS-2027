using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Authentication;

/// <summary>
/// Issues short-lived HS256 bearer tokens. Claims carry the user id (<c>sub</c>), session id
/// (<c>sid</c>), display name and roles so the API can authorise without a database round-trip.
/// </summary>
public sealed class JwtTokenService(
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions,
    IClock clock) : IAccessTokenIssuer
{
    public AccessToken Issue(User user, Guid sessionId)
    {
        ArgumentNullException.ThrowIfNull(user);

        var jwt = jwtOptions.Value;

        if (string.IsNullOrWhiteSpace(jwt.SigningKey))
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is not configured, so access tokens cannot be issued.");
        }

        var now = clock.UtcNow;
        var expiresAt = now + authOptions.Value.AccessTokenLifetime;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString("D", CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString("D", CultureInfo.InvariantCulture)),
            new("sid", sessionId.ToString("D", CultureInfo.InvariantCulture)),
            new("name", user.DisplayName)
        };

        claims.AddRange(user.Roles.Select(role => new Claim("role", role)));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
