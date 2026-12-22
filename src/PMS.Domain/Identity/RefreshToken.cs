using PMS.Domain.Common;

namespace PMS.Domain.Identity;

/// <summary>
/// A single-use refresh token belonging to a <see cref="UserSession"/>. Only the SHA-256 hash of the
/// token is persisted, so a store disclosure does not hand out usable tokens.
/// </summary>
public sealed class RefreshToken : Entity
{
    public Guid SessionId { get; set; }

    public Guid UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the token has been exchanged for a new pair.</summary>
    public DateTimeOffset? ConsumedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Hash of the token that replaced this one, for rotation auditing.</summary>
    public string? ReplacedByHash { get; set; }

    public bool IsUsable(DateTimeOffset now) =>
        ConsumedAt is null && RevokedAt is null && ExpiresAt > now;
}
