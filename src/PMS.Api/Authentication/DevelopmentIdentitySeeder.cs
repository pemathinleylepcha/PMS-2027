using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Infrastructure.Identity;

namespace PMS.Api.Authentication;

/// <summary>
/// Seeds the development identity fixture at startup. Only invoked when the environment is Development.
/// </summary>
public static partial class DevelopmentIdentitySeeder
{
    public const string SeedPasswordKey = "Auth:SeedPassword";

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        await using var scope = services.CreateAsyncScope();

        var users = scope.ServiceProvider.GetRequiredService<IUserStore>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var password = configuration[SeedPasswordKey];
        var usingDefault = string.IsNullOrWhiteSpace(password);

        if (string.IsNullOrWhiteSpace(password))
        {
            password = DevelopmentUserSeeder.DefaultPassword;
        }

        var added = await DevelopmentUserSeeder
            .SeedAsync(users, passwordHasher, password, cancellationToken)
            .ConfigureAwait(false);

        if (added.Count > 0)
        {
            LogSeeded(logger, added.Count, string.Join(", ", added), usingDefault);
        }
    }

    [LoggerMessage(
        EventId = 1100,
        Level = LogLevel.Warning,
        Message = "Seeded {Count} development users ({Emails}). DefaultPassword={UsingDefault}")]
    private static partial void LogSeeded(ILogger logger, int count, string emails, bool usingDefault);
}
