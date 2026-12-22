using PMS.Domain.Identity;

namespace PMS.Application.Identity.Abstractions;

/// <summary>Session persistence. Backed by an in-memory store today, Redis or SQL later.</summary>
public interface ISessionStore
{
    Task AddAsync(UserSession session, CancellationToken cancellationToken);

    Task<UserSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken);

    Task UpdateAsync(UserSession session, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSession>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);
}
