namespace PMS.Application.Identity;

/// <summary>
/// Sign-in, token rotation and session lifecycle. The API layer only translates HTTP to these calls;
/// all credential, rotation and revocation rules live here.
/// </summary>
public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginCommand command, CancellationToken cancellationToken);

    Task<AuthResult> RefreshAsync(RefreshCommand command, CancellationToken cancellationToken);

    /// <summary>Revokes the session that owns <paramref name="refreshToken"/>. Idempotent.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes every active session for the user. Returns how many were revoked.</summary>
    Task<int> LogoutAllAsync(Guid userId, CancellationToken cancellationToken);

    Task<AuthenticatedUser?> GetUserAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken);
}
