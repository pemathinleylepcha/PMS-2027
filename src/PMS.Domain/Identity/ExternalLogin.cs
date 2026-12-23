using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// Links a user to an external identity (Google, Microsoft, or any OIDC provider). The pair
/// (<see cref="Provider"/>, <see cref="ProviderSubject"/>) is the stable key; the email is informational
/// because a provider may change it.
/// </summary>
public sealed class ExternalLogin : Entity
{
    public Guid UserId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ProviderSubject { get; set; } = string.Empty;

    public string? Email { get; set; }

    public DateTimeOffset LinkedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }
}
