using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// A person who can sign in. The password is only ever stored as a hash produced by
/// <c>IPasswordHasher</c>; the plaintext never reaches this type.
/// </summary>
public sealed class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;

    /// <summary>Upper-invariant form of <see cref="Email"/> used for lookups and uniqueness.</summary>
    public string NormalizedEmail { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset? LastLoginAt { get; set; }

    public List<string> Roles { get; set; } = [];

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.Ordinal);
}
