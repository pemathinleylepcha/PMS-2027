using System.Collections.Concurrent;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>Process-local external login store. Placeholder until it moves to SQL with the user table.</summary>
public sealed class InMemoryExternalLoginStore : IExternalLoginStore
{
    private readonly ConcurrentDictionary<(string Provider, string Subject), ExternalLogin> _logins = new();

    public Task<ExternalLogin?> FindAsync(string provider, string providerSubject, CancellationToken cancellationToken) =>
        Task.FromResult(_logins.GetValueOrDefault((provider, providerSubject)));

    public Task AddAsync(ExternalLogin login, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);

        _logins[(login.Provider, login.ProviderSubject)] = login;

        return Task.CompletedTask;
    }

    public Task UpdateAsync(ExternalLogin login, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);

        _logins[(login.Provider, login.ProviderSubject)] = login;

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ExternalLogin>> ListForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ExternalLogin> matches = _logins.Values
            .Where(login => login.UserId == userId)
            .ToArray();

        return Task.FromResult(matches);
    }
}
