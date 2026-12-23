using PMS.Application.Identity.Abstractions;
using PMS.Infrastructure.Identity;

namespace PMS.Api.Authentication;

/// <summary>
/// Seeds the development identity fixture at startup. Only invoked when the environment is Development.
/// </summary>
public static partial class DevelopmentIdentitySeeder
{
    public static async Task SeedAsync(
        IServiceProvider services,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(logger);

        await using var scope = services.CreateAsyncScope();

        var users = scope.ServiceProvider.GetRequiredService<IUserStore>();

        var added = await DevelopmentUserSeeder
            .SeedAsync(users, cancellationToken)
            .ConfigureAwait(false);

        if (added.Count > 0)
        {
            LogSeeded(logger, added.Count, string.Join(", ", added));
        }
    }

    [LoggerMessage(
        EventId = 1100,
        Level = LogLevel.Warning,
        Message = "Seeded {Count} development users ({Emails}). Sign in with an emailed link; the link is logged by the development email sender.")]
    private static partial void LogSeeded(ILogger logger, int count, string emails);
}
