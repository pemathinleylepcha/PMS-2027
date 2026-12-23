using PMS.Domain.Identity;

namespace PMS.Application.Identity.Abstractions;

/// <summary>Single-use sign-in link persistence, keyed by token hash. In-memory today, Redis or SQL later.</summary>
public interface ILoginLinkStore
{
    Task AddAsync(LoginLinkToken token, CancellationToken cancellationToken);

    Task<LoginLinkToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task UpdateAsync(LoginLinkToken token, CancellationToken cancellationToken);
}
