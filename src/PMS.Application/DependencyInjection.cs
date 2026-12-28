using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Appraisals;
using PMS.Application.Campaigns;
using PMS.Application.Common;
using PMS.Application.Common.Abstractions;
using PMS.Application.Forms;
using PMS.Application.Identity;

namespace PMS.Application;

/// <summary>
/// Composition root for the application layer. Keeps service registration out of the API project.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<IClock, SystemClock>();

        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .Validate(
                options => options.AccessTokenLifetime > TimeSpan.Zero
                    && options.RefreshTokenLifetime > TimeSpan.Zero
                    && options.SessionLifetime > TimeSpan.Zero
                    && options.LoginLinkLifetime > TimeSpan.Zero,
                "Auth token, link and session lifetimes must all be positive.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.MagicLinkBaseUrl),
                "Auth:MagicLinkBaseUrl must be set so emailed sign-in links have a destination.")
            .ValidateOnStart();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFormService, FormService>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<ICampaignService, CampaignService>();
        services.AddScoped<IAppraisalService, AppraisalService>();

        return services;
    }
}
