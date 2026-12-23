using System.Collections.Concurrent;
using System.Threading.RateLimiting;

namespace PMS.Api.Authentication;

/// <summary>Named rate-limit policies applied to endpoints with <c>[EnableRateLimiting]</c>.</summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Guards the endpoints that send mail or accept a credential. Partitioned by client IP so one
    /// caller cannot exhaust the budget for everyone, and deliberately tight because each request can
    /// trigger an email.
    /// </summary>
    public const string EmailLogin = "email-login";

    public const string PermitLimitKey = "RateLimiting:EmailLogin:PermitLimit";
    public const string WindowSecondsKey = "RateLimiting:EmailLogin:WindowSeconds";

    public static IServiceCollection AddPmsRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var permitLimit = configuration.GetValue(PermitLimitKey, 10);
        var window = TimeSpan.FromSeconds(configuration.GetValue(WindowSecondsKey, 60));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(EmailLogin, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = window,
                        QueueLimit = 0,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                    }));
        });

        return services;
    }
}
