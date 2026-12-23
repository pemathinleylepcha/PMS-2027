namespace PMS.Application.Identity;

/// <summary>
/// Passwordless sign-in, token rotation and session lifecycle. The API layer only translates HTTP to
/// these calls; all link, rotation and revocation rules live here.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Issues a single-use sign-in link for a provisioned account and emails it. Returns
    /// <see langword="true"/> when a link was sent. Callers must not reveal that value to the client,
    /// so an unknown address is indistinguishable from a delivered link.
    /// </summary>
    Task<bool> StartEmailLoginAsync(StartEmailLoginCommand command, CancellationToken cancellationToken);

    /// <summary>Exchanges an emailed link token for a session. The link is single-use.</summary>
    Task<AuthResult> VerifyEmailLinkAsync(VerifyEmailLinkCommand command, CancellationToken cancellationToken);

    /// <summary>Exchanges a validated external provider ID token for a session.</summary>
    Task<AuthResult> LoginWithExternalAsync(ExternalLoginCommand command, CancellationToken cancellationToken);

    Task<AuthResult> RefreshAsync(RefreshCommand command, CancellationToken cancellationToken);

    /// <summary>Revokes the session that owns <paramref name="refreshToken"/>. Idempotent.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes every active session for the user. Returns how many were revoked.</summary>
    Task<int> LogoutAllAsync(Guid userId, CancellationToken cancellationToken);

    Task<AuthenticatedUser?> GetUserAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken);
}
