using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Infrastructure.Authentication;
using PMS.Infrastructure.Caching;
using PMS.Infrastructure.Email;
using PMS.Infrastructure.Identity;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure;

/// <summary>
/// Composition root for infrastructure concerns: persistence, caching, outbound email and identity.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var connectionString = configuration.GetConnectionString("Pms")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=Pms;Trusted_Connection=True;TrustServerCertificate=True";

        services.AddDbContext<PmsDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddOptions<SendGridOptions>()
            .Bind(configuration.GetSection(SendGridOptions.SectionName));

        var redis = configuration.GetSection(RedisOptions.SectionName).Get<RedisOptions>() ?? new RedisOptions();
        services.AddOptions<RedisOptions>().Bind(configuration.GetSection(RedisOptions.SectionName));

        if (redis.IsConfigured)
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redis.ConnectionString;
                options.InstanceName = redis.InstanceName;
            });
        }
        else
        {
            // Local development / CI fallback: no Redis required, cache is process-local.
            services.AddDistributedMemoryCache();
        }

        AddIdentity(services, configuration, environment);

        return services;
    }

    private static void AddIdentity(
        IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName));

        services.AddOptions<ExternalProvidersOptions>()
            .Bind(configuration.GetSection(ExternalProvidersOptions.SectionName));

        services.AddSingleton<IAccessTokenIssuer, JwtTokenService>();
        services.AddSingleton<IExternalIdentityValidator, OidcExternalIdentityValidator>();

        if (environment.IsDevelopment())
        {
            // No provider configured locally: log the message so the sign-in link is visible in the console.
            services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, UnconfiguredEmailSender>();
        }

        // Placeholder stores. Swap these registrations for EF Core / Redis implementations without
        // touching the application layer, which only depends on the abstractions.
        services.AddSingleton<IUserStore, InMemoryUserStore>();
        services.AddSingleton<ISessionStore, InMemorySessionStore>();
        services.AddSingleton<IRefreshTokenStore, InMemoryRefreshTokenStore>();
        services.AddSingleton<ILoginLinkStore, InMemoryLoginLinkStore>();
        services.AddSingleton<IExternalLoginStore, InMemoryExternalLoginStore>();
    }
}
