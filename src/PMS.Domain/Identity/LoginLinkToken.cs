using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// A single-use sign-in link delivered by email. Only the SHA-256 hash of the link token is stored, so a
/// store disclosure does not hand out usable links. Consuming a link creates a <see cref="UserSession"/>.
/// </summary>
public sealed class LoginLinkToken : Entity
{
    public Guid UserId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public string? RequestedIpAddress { get; set; }

    public string? RequestedUserAgent { get; set; }

    public bool IsUsable(DateTimeOffset now) => ConsumedAt is null && ExpiresAt > now;
}
