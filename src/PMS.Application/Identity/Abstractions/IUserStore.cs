using PMS.Domain.Identity;

namespace PMS.Application.Identity.Abstractions;

/// <summary>Read/write access to user records. Backed by an in-memory store today, SQL later.</summary>
public interface IUserStore
{
    Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>All users, ordered by email. Used by the administration surface.</summary>
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken);

    Task AddAsync(User user, CancellationToken cancellationToken);

    Task UpdateAsync(User user, CancellationToken cancellationToken);

    /// <summary>Removes a user. Returns false when no such user exists.</summary>
    Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken);
}
