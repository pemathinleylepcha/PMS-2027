using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Caching;
using PMS.Infrastructure.Email;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure;

/// <summary>
/// Composition root for infrastructure concerns: persistence, caching and outbound email.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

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

        return services;
    }
}
