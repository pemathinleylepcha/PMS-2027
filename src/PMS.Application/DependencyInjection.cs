using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common;
using PMS.Application.Common.Abstractions;

namespace PMS.Application;

/// <summary>
/// Composition root for the application layer. Keeps service registration out of the API project.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IClock, SystemClock>();

        return services;
    }
}
