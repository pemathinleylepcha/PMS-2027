using PMS.Domain.Identity;

namespace PMS.Application.Identity.Abstractions;

/// <summary>External provider identity persistence. In-memory today, SQL later.</summary>
public interface IExternalLoginStore
{
    Task<ExternalLogin?> FindAsync(string provider, string providerSubject, CancellationToken cancellationToken);

    Task AddAsync(ExternalLogin login, CancellationToken cancellationToken);

    Task UpdateAsync(ExternalLogin login, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExternalLogin>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);
}
