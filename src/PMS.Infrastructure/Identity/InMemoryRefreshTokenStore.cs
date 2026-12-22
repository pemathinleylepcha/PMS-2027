using System.Collections.Concurrent;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>
/// Process-local refresh-token store keyed by token hash. Placeholder until tokens move to Redis,
/// where TTL expiry replaces the manual <see cref="RefreshToken.ExpiresAt"/> sweep.
/// </summary>
public sealed class InMemoryRefreshTokenStore : IRefreshTokenStore
{
    private readonly ConcurrentDictionary<string, RefreshToken> _tokens = new(StringComparer.Ordinal);

    public Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);

        _tokens[token.TokenHash] = token;

        return Task.CompletedTask;
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(_tokens.GetValueOrDefault(tokenHash));

    public Task UpdateAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);

        _tokens[token.TokenHash] = token;

        return Task.CompletedTask;
    }

    public Task RevokeAllForSessionAsync(
        Guid sessionId,
        DateTimeOffset revokedAt,
        string reason,
        CancellationToken cancellationToken)
    {
        foreach (var token in _tokens.Values.Where(token => token.SessionId == sessionId && token.RevokedAt is null))
        {
            token.RevokedAt = revokedAt;
        }

        return Task.CompletedTask;
    }
}
