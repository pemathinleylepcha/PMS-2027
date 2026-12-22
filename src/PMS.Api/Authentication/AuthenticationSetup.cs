using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using PMS.Infrastructure.Authentication;

namespace PMS.Api.Authentication;

/// <summary>
/// Wires bearer authentication and the deny-by-default authorisation policy.
/// </summary>
public static class AuthenticationSetup
{
    public static IServiceCollection AddPmsJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        // Local development has no secret store. Mint an ephemeral key instead of committing one, and
        // accept that tokens stop validating on restart — the intended development behaviour.
        var ephemeralKey = string.IsNullOrWhiteSpace(jwt.SigningKey) && environment.IsDevelopment()
            ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            : null;

        if (ephemeralKey is not null)
        {
            jwt.SigningKey = ephemeralKey;
        }

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName));

        if (ephemeralKey is not null)
        {
            // Runs after Bind, so the issuer and the validator agree on the generated key.
            services.Configure<JwtOptions>(options => options.SigningKey = ephemeralKey);
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = !string.IsNullOrWhiteSpace(jwt.Issuer),
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = !string.IsNullOrWhiteSpace(jwt.Audience),
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ClockSkew = jwt.ClockSkew,
                    ValidateIssuerSigningKey = !string.IsNullOrWhiteSpace(jwt.SigningKey),
                    IssuerSigningKey = string.IsNullOrWhiteSpace(jwt.SigningKey)
                        ? null
                        : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization(options =>
        {
            // Deny by default: an endpoint must opt out with [AllowAnonymous] to be reachable.
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }
}
