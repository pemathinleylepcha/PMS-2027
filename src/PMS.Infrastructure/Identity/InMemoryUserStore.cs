using System.Collections.Concurrent;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>
/// Process-local user store. Placeholder until the EF Core <c>PmsDbContext</c> mapping lands;
/// registered as a singleton so seeded users survive for the lifetime of the process.
/// </summary>
public sealed class InMemoryUserStore : IUserStore
{
    private readonly ConcurrentDictionary<Guid, User> _users = new();

    public Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var match = _users.Values.FirstOrDefault(user =>
            string.Equals(user.NormalizedEmail, normalizedEmail, StringComparison.Ordinal));

        return Task.FromResult(match);
    }

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(_users.GetValueOrDefault(userId));

    public Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<User> all = _users.Values
            .OrderBy(user => user.Email, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(all);
    }

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        _users[user.Id] = user;

        return Task.CompletedTask;
    }

    public Task UpdateAsync(User user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        _users[user.Id] = user;

        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(_users.TryRemove(userId, out _));
}
