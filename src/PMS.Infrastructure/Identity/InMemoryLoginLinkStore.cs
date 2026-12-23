using System.Collections.Concurrent;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>
/// Process-local sign-in link store keyed by token hash. Placeholder until links move to Redis, where
/// TTL expiry replaces the manual <see cref="LoginLinkToken.ExpiresAt"/> check.
/// </summary>
public sealed class InMemoryLoginLinkStore : ILoginLinkStore
{
    private readonly ConcurrentDictionary<string, LoginLinkToken> _tokens = new(StringComparer.Ordinal);

    public Task AddAsync(LoginLinkToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);

        _tokens[token.TokenHash] = token;

        return Task.CompletedTask;
    }

    public Task<LoginLinkToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(_tokens.GetValueOrDefault(tokenHash));

    public Task UpdateAsync(LoginLinkToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);

        _tokens[token.TokenHash] = token;

        return Task.CompletedTask;
    }
}
