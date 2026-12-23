using Microsoft.EntityFrameworkCore;
using PMS.Application.Seeding;
using PMS.Infrastructure.Persistence;

namespace PMS.Api.Seeding;

/// <summary>
/// Runs the configured <see cref="IDataSeeder"/> once at startup. Development seeds by default so a
/// fresh clone is usable immediately; any other environment must opt in with <c>Seed:Enabled</c>.
/// </summary>
public static partial class StartupDataSeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(logger);

        var options = configuration.GetSection(SeedOptions.SectionName).Get<SeedOptions>() ?? new SeedOptions();

        if (!options.Enabled && !environment.IsDevelopment())
        {
            LogSkipped(logger, environment.EnvironmentName);

            return;
        }

        await using var scope = services.CreateAsyncScope();

        if (options.EnsureSchema && SeedProviders.IsSql(options.Provider))
        {
            // Development convenience only. Production schema changes belong in migrations.
            var db = scope.ServiceProvider.GetRequiredService<PmsDbContext>();

            await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
        }

        var seeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();
        var result = await seeder.SeedAsync(cancellationToken).ConfigureAwait(false);

        LogSeeded(logger, options.Provider, result.UsersCreated, result.UsersSkipped);
    }

    [LoggerMessage(
        EventId = 1100,
        Level = LogLevel.Warning,
        Message = "Seeded {Created} users via the {Provider} seeder ({Skipped} already present). Sign in with an emailed link; the link is logged by the development email sender.")]
    private static partial void LogSeeded(ILogger logger, string provider, int created, int skipped);

    [LoggerMessage(
        EventId = 1101,
        Level = LogLevel.Information,
        Message = "Seeding skipped in {Environment}; set Seed:Enabled to seed this environment.")]
    private static partial void LogSkipped(ILogger logger, string environment);
}
