using PMS.Domain.Identity;

namespace PMS.Application.Identity.Abstractions;

/// <summary>Refresh-token persistence, keyed by token hash. In-memory today, Redis or SQL later.</summary>
public interface IRefreshTokenStore
{
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task UpdateAsync(RefreshToken token, CancellationToken cancellationToken);

    Task RevokeAllForSessionAsync(Guid sessionId, DateTimeOffset revokedAt, string reason, CancellationToken cancellationToken);
}
