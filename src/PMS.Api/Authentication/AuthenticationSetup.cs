using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using PMS.Application.Identity;
using PMS.Infrastructure.Authentication;

namespace PMS.Api.Authentication;

/// <summary>
/// Wires bearer authentication, the browser cookie and the deny-by-default authorisation policy.
/// </summary>
public static class AuthenticationSetup
{
    /// <summary>
    /// Scheme that picks a handler per request: a bearer token when the request carries one, the cookie
    /// otherwise. It is the default authenticate scheme, so <c>HttpContext.User</c> is populated for a
    /// browser page as well as for an API call.
    /// </summary>
    private const string SmartScheme = "PmsSmart";

    public static IServiceCollection AddPmsJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();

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
            .AddAuthentication(options =>
            {
                // Authenticate through the selector, but challenge with bearer so an unauthenticated API
                // call still answers 401 instead of redirecting to the sign-in page.
                options.DefaultScheme = SmartScheme;
                options.DefaultAuthenticateScheme = SmartScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddPolicyScheme(SmartScheme, SmartScheme, options =>
            {
                options.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(Microsoft.Net.Http.Headers.HeaderNames.Authorization)
                        ? JwtBearerDefaults.AuthenticationScheme
                        : PmsCookieDefaults.Scheme;
            })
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
            })
            // Browser pages only. Never the default challenge scheme, so an unauthenticated API call
            // still answers 401 rather than redirecting to the sign-in page.
            .AddCookie(PmsCookieDefaults.Scheme, options =>
            {
                options.Cookie.Name = PmsCookieDefaults.CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.LoginPath = PmsCookieDefaults.SignInPath;
                options.LogoutPath = PmsCookieDefaults.SignOutPath;
                options.AccessDeniedPath = PmsCookieDefaults.SignInPath;
                options.ExpireTimeSpan = auth.SessionLifetime;
                options.SlidingExpiration = false;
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
