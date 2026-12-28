using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PMS.Application.Appraisals.Abstractions;
using PMS.Application.Campaigns;
using PMS.Application.Common.Abstractions;
using PMS.Application.Forms;
using PMS.Application.Forms.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Application.Seeding;
using PMS.Infrastructure.Appraisals;
using PMS.Infrastructure.Authentication;
using PMS.Infrastructure.Caching;
using PMS.Infrastructure.Email;
using PMS.Infrastructure.Forms;
using PMS.Infrastructure.Identity;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Seeding;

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

        // GetConnectionString returns "" when the key exists but is empty, so a null-coalescing
        // fallback never fires and EF is handed an empty string ("database '' on server ''").
        var configured = configuration.GetConnectionString("Pms");
        var connectionString = string.IsNullOrWhiteSpace(configured)
            ? "Server=(localdb)\\MSSQLLocalDB;Database=Pms;Trusted_Connection=True;TrustServerCertificate=True"
            : configured;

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
        AddSeeding(services, configuration);
        AddForms(services, configuration);

        return services;
    }

    private static void AddForms(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<FormStoreOptions>()
            .Bind(configuration.GetSection(FormStoreOptions.SectionName));

        var provider = configuration.GetSection(FormStoreOptions.SectionName).Get<FormStoreOptions>()?.Provider
            ?? FormStoreProviders.InMemory;

        // Same rule as seeding: the store the API reads must be the one it is configured for.
        if (FormStoreProviders.IsSql(provider))
        {
            services.AddScoped<IFormTemplateStore, EfFormTemplateStore>();
            services.AddScoped<IFormSubmissionStore, EfFormSubmissionStore>();
            services.AddScoped<IFormUploadStore, EfFormUploadStore>();
        }
        else
        {
            services.AddSingleton<IFormTemplateStore, InMemoryFormTemplateStore>();
            services.AddSingleton<IFormSubmissionStore, InMemoryFormSubmissionStore>();
            services.AddSingleton<IFormUploadStore, InMemoryFormUploadStore>();
        }

        // Upload bytes always land on disk, whatever the metadata store is.
        services.AddSingleton<IFormFileStorage, LocalFormFileStorage>();
    }

    private static void AddSeeding(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SeedOptions>()
            .Bind(configuration.GetSection(SeedOptions.SectionName));

        var provider = configuration.GetSection(SeedOptions.SectionName).Get<SeedOptions>()?.Provider
            ?? SeedProviders.InMemory;

        // The seeder must write to the same store the application reads from, or seeded rows are
        // invisible to the running API. Provider is configuration, not a runtime guess.
        if (SeedProviders.IsSql(provider))
        {
            services.AddScoped<IDataSeeder, SqlDataSeeder>();
        }
        else
        {
            services.AddScoped<IDataSeeder, InMemoryDataSeeder>();
        }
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
        services.AddSingleton<ICampaignStore, InMemoryCampaignStore>();
        services.AddSingleton<IAppraisalStore, InMemoryAppraisalStore>();
        services.AddSingleton<ISessionStore, InMemorySessionStore>();
        services.AddSingleton<IRefreshTokenStore, InMemoryRefreshTokenStore>();
        services.AddSingleton<ILoginLinkStore, InMemoryLoginLinkStore>();
        services.AddSingleton<IExternalLoginStore, InMemoryExternalLoginStore>();
    }
}
