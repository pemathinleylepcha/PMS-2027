using Microsoft.Extensions.Options;
using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Application.Identity;

/// <inheritdoc />
public sealed class AuthService(
    IUserStore users,
    ISessionStore sessions,
    IRefreshTokenStore refreshTokens,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer accessTokens,
    IClock clock,
    IOptions<AuthOptions> options) : IAuthService
{
    private AuthOptions Options => options.Value;

    public async Task<AuthResult> LoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await users
            .FindByNormalizedEmailAsync(NormalizeEmail(command.Email), cancellationToken)
            .ConfigureAwait(false);

        // Verify even when the account is unknown so response timing does not reveal which emails exist.
        var passwordValid = passwordHasher.Verify(command.Password, user?.PasswordHash ?? string.Empty);

        if (user is null || !passwordValid)
        {
            return AuthResult.Fail(AuthFailureReason.InvalidCredentials, "Email or password is incorrect.");
        }

        if (!user.IsActive)
        {
            return AuthResult.Fail(AuthFailureReason.AccountDisabled, "This account is disabled.");
        }

        var now = clock.UtcNow;
        var session = new UserSession
        {
            UserId = user.Id,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + Options.SessionLifetime,
            IpAddress = command.IpAddress,
            UserAgent = command.UserAgent
        };

        await sessions.AddAsync(session, cancellationToken).ConfigureAwait(false);

        var tokens = await IssueAsync(user, session, now, cancellationToken).ConfigureAwait(false);

        user.LastLoginAt = now;
        await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

        return AuthResult.Success(tokens, ToAuthenticatedUser(user, session.Id));
    }

    public async Task<AuthResult> RefreshAsync(RefreshCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = clock.UtcNow;
        var token = await refreshTokens
            .FindByHashAsync(TokenHash.Compute(command.RefreshToken), cancellationToken)
            .ConfigureAwait(false);

        if (token is null)
        {
            return AuthResult.Fail(AuthFailureReason.InvalidToken, "The refresh token is not recognised.");
        }

        var session = await sessions.FindAsync(token.SessionId, cancellationToken).ConfigureAwait(false);

        if (session is null)
        {
            return AuthResult.Fail(AuthFailureReason.InvalidToken, "The refresh token is not recognised.");
        }

        if (token.ConsumedAt is not null || token.RevokedAt is not null)
        {
            // A rotated token presented again means the value leaked: kill the whole session.
            await RevokeSessionAsync(session, now, "refresh-token-reuse", cancellationToken).ConfigureAwait(false);

            return AuthResult.Fail(
                AuthFailureReason.TokenRevoked,
                "This refresh token has already been used. Sign in again.");
        }

        if (token.ExpiresAt <= now)
        {
            return AuthResult.Fail(AuthFailureReason.TokenExpired, "The refresh token has expired.");
        }

        if (!session.IsActive(now))
        {
            return AuthResult.Fail(AuthFailureReason.SessionExpired, "The session has expired. Sign in again.");
        }

        var user = await users.FindByIdAsync(token.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            await RevokeSessionAsync(session, now, "account-disabled", cancellationToken).ConfigureAwait(false);

            return AuthResult.Fail(AuthFailureReason.AccountDisabled, "This account is disabled.");
        }

        token.ConsumedAt = now;
        var replacement = RefreshTokenValue.Create();
        token.ReplacedByHash = replacement.Hash;
        await refreshTokens.UpdateAsync(token, cancellationToken).ConfigureAwait(false);

        var next = new RefreshToken
        {
            SessionId = session.Id,
            UserId = user.Id,
            TokenHash = replacement.Hash,
            CreatedAt = now,
            ExpiresAt = now + Options.RefreshTokenLifetime
        };

        await refreshTokens.AddAsync(next, cancellationToken).ConfigureAwait(false);

        session.LastSeenAt = now;
        await sessions.UpdateAsync(session, cancellationToken).ConfigureAwait(false);

        var access = accessTokens.Issue(user, session.Id);

        return AuthResult.Success(
            new AuthTokens(access.Value, access.ExpiresAt, replacement.PlainText, next.ExpiresAt, session.Id),
            ToAuthenticatedUser(user, session.Id));
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);

        var token = await refreshTokens
            .FindByHashAsync(TokenHash.Compute(refreshToken), cancellationToken)
            .ConfigureAwait(false);

        if (token is null)
        {
            return;
        }

        var session = await sessions.FindAsync(token.SessionId, cancellationToken).ConfigureAwait(false);

        if (session is null)
        {
            return;
        }

        await RevokeSessionAsync(session, clock.UtcNow, "logout", cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> LogoutAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var all = await sessions.ListForUserAsync(userId, cancellationToken).ConfigureAwait(false);
        var revoked = 0;

        foreach (var session in all.Where(session => session.IsActive(now)))
        {
            await RevokeSessionAsync(session, now, "logout-all", cancellationToken).ConfigureAwait(false);
            revoked++;
        }

        return revoked;
    }

    public async Task<AuthenticatedUser?> GetUserAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return null;
        }

        var session = await sessions.FindAsync(sessionId, cancellationToken).ConfigureAwait(false);

        if (session is null || !session.IsActive(clock.UtcNow))
        {
            return null;
        }

        return ToAuthenticatedUser(user, session.Id);
    }

    public async Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var all = await sessions.ListForUserAsync(userId, cancellationToken).ConfigureAwait(false);

        return all
            .Where(session => session.IsActive(now))
            .OrderByDescending(session => session.LastSeenAt)
            .Select(session => new SessionInfo(
                session.Id,
                session.CreatedAt,
                session.LastSeenAt,
                session.ExpiresAt,
                session.IpAddress,
                session.UserAgent,
                session.Id == currentSessionId))
            .ToArray();
    }

    private async Task<AuthTokens> IssueAsync(
        User user,
        UserSession session,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var refresh = RefreshTokenValue.Create();
        var entity = new RefreshToken
        {
            SessionId = session.Id,
            UserId = user.Id,
            TokenHash = refresh.Hash,
            CreatedAt = now,
            ExpiresAt = now + Options.RefreshTokenLifetime
        };

        await refreshTokens.AddAsync(entity, cancellationToken).ConfigureAwait(false);

        var access = accessTokens.Issue(user, session.Id);

        return new AuthTokens(access.Value, access.ExpiresAt, refresh.PlainText, entity.ExpiresAt, session.Id);
    }

    private async Task RevokeSessionAsync(
        UserSession session,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken)
    {
        session.Revoke(now, reason);
        await sessions.UpdateAsync(session, cancellationToken).ConfigureAwait(false);
        await refreshTokens
            .RevokeAllForSessionAsync(session.Id, now, reason, cancellationToken)
            .ConfigureAwait(false);
    }

    private static AuthenticatedUser ToAuthenticatedUser(User user, Guid sessionId) =>
        new(user.Id, user.Email, user.DisplayName, user.Roles.ToArray(), sessionId);

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}
