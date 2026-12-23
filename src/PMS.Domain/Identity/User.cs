using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// A person who can sign in. There is no password: identity is proven either by a single-use link
/// delivered to <see cref="Email"/> or by an external OAuth/OIDC provider.
/// </summary>
public sealed class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;

    /// <summary>Upper-invariant form of <see cref="Email"/> used for lookups and uniqueness.</summary>
    public string NormalizedEmail { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    /// <summary>Set the first time the address is proven, by link or by a verified provider claim.</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public List<string> Roles { get; set; } = [];

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.Ordinal);
}
