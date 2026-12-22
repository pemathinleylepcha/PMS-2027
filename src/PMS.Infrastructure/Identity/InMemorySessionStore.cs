using System.Collections.Concurrent;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>
/// Process-local session store. Placeholder until sessions move to Redis (fast expiry) or SQL (audit).
/// </summary>
public sealed class InMemorySessionStore : ISessionStore
{
    private readonly ConcurrentDictionary<Guid, UserSession> _sessions = new();

    public Task AddAsync(UserSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);

        _sessions[session.Id] = session;

        return Task.CompletedTask;
    }

    public Task<UserSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.GetValueOrDefault(sessionId));

    public Task UpdateAsync(UserSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);

        _sessions[session.Id] = session;

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserSession>> ListForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        IReadOnlyList<UserSession> matches = _sessions.Values
            .Where(session => session.UserId == userId)
            .ToArray();

        return Task.FromResult(matches);
    }
}
