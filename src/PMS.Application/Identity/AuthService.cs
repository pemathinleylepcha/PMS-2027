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
    ILoginLinkStore loginLinks,
    IExternalLoginStore externalLogins,
    IExternalIdentityValidator externalIdentityValidator,
    IEmailSender emailSender,
    IAccessTokenIssuer accessTokens,
    IClock clock,
    IOptions<AuthOptions> options) : IAuthService
{
    private AuthOptions Options => options.Value;

    public async Task<bool> StartEmailLoginAsync(StartEmailLoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await users
            .FindByNormalizedEmailAsync(NormalizeEmail(command.Email), cancellationToken)
            .ConfigureAwait(false);

        // Unknown, disabled or out-of-domain addresses get no link. The caller still answers 202 so the
        // response cannot be used to discover which addresses are provisioned.
        if (user is null || !user.IsActive || !IsDomainAllowed(user.Email))
        {
            return false;
        }

        var now = clock.UtcNow;
        var token = OpaqueToken.Create();

        await loginLinks.AddAsync(
            new LoginLinkToken
            {
                UserId = user.Id,
                Email = user.Email,
                TokenHash = token.Hash,
                CreatedAt = now,
                ExpiresAt = now + Options.LoginLinkLifetime,
                RequestedIpAddress = command.IpAddress,
                RequestedUserAgent = command.UserAgent
            },
            cancellationToken).ConfigureAwait(false);

        var link = BuildMagicLink(token.PlainText);

        await emailSender.SendAsync(
            new EmailMessage(
                user.Email,
                "Your PMS sign-in link",
                $"""
                 Hello {user.DisplayName},

                 Use the link below to sign in to PMS. It expires in
                 {Math.Round(Options.LoginLinkLifetime.TotalMinutes)} minutes and can be used once.

                 {link}

                 If you did not request this, you can ignore this email.
                 """),
            cancellationToken).ConfigureAwait(false);

        return true;
    }

    public async Task<AuthResult> VerifyEmailLinkAsync(VerifyEmailLinkCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = clock.UtcNow;
        var link = await loginLinks
            .FindByHashAsync(TokenHash.Compute(command.Token), cancellationToken)
            .ConfigureAwait(false);

        if (link is null)
        {
            return AuthResult.Fail(AuthFailureReason.InvalidToken, "This sign-in link is not recognised.");
        }

        if (link.ConsumedAt is not null)
        {
            return AuthResult.Fail(AuthFailureReason.TokenRevoked, "This sign-in link has already been used.");
        }

        if (link.ExpiresAt <= now)
        {
            return AuthResult.Fail(AuthFailureReason.TokenExpired, "This sign-in link has expired. Request a new one.");
        }

        var user = await users.FindByIdAsync(link.UserId, cancellationToken).ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return AuthResult.Fail(AuthFailureReason.AccountDisabled, "This account is disabled.");
        }

        link.ConsumedAt = now;
        await loginLinks.UpdateAsync(link, cancellationToken).ConfigureAwait(false);

        user.EmailVerifiedAt ??= now;

        return await SignInAsync(user, command.IpAddress, command.UserAgent, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AuthResult> LoginWithExternalAsync(ExternalLoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var identity = await externalIdentityValidator
            .ValidateAsync(command.Provider, command.IdToken, cancellationToken)
            .ConfigureAwait(false);

        if (identity is null)
        {
            return AuthResult.Fail(AuthFailureReason.InvalidToken, "The provider token could not be validated.");
        }

        var now = clock.UtcNow;
        var link = await externalLogins
            .FindAsync(identity.Provider, identity.Subject, cancellationToken)
            .ConfigureAwait(false);

        User? user;

        if (link is not null)
        {
            link.LastUsedAt = now;
            await externalLogins.UpdateAsync(link, cancellationToken).ConfigureAwait(false);

            user = await users.FindByIdAsync(link.UserId, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            // First sign-in with this provider: link it to an existing provisioned account by email.
            // A provider-verified email is required, otherwise anyone could claim an address.
            if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email))
            {
                return AuthResult.Fail(
                    AuthFailureReason.InvalidCredentials,
                    "The provider did not return a verified email address.");
            }

            user = await users
                .FindByNormalizedEmailAsync(NormalizeEmail(identity.Email), cancellationToken)
                .ConfigureAwait(false);

            if (user is null)
            {
                return AuthResult.Fail(
                    AuthFailureReason.InvalidCredentials,
                    "No PMS account is provisioned for this address.");
            }

            await externalLogins.AddAsync(
                new ExternalLogin
                {
                    UserId = user.Id,
                    Provider = identity.Provider,
                    ProviderSubject = identity.Subject,
                    Email = identity.Email,
                    LinkedAt = now,
                    LastUsedAt = now
                },
                cancellationToken).ConfigureAwait(false);
        }

        if (user is null || !user.IsActive)
        {
            return AuthResult.Fail(AuthFailureReason.AccountDisabled, "This account is disabled.");
        }

        if (identity.EmailVerified)
        {
            user.EmailVerifiedAt ??= now;
        }

        return await SignInAsync(user, command.IpAddress, command.UserAgent, cancellationToken).ConfigureAwait(false);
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

        if (session is null || session.UserId != token.UserId)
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
        var replacement = OpaqueToken.Create();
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

        if (session is null || session.UserId != token.UserId)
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

        // The session must belong to the user the token names. Without this check a token carrying one
        // user's subject and another user's session id would be accepted.
        if (session is null || session.UserId != userId || !session.IsActive(clock.UtcNow))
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

    private async Task<AuthResult> SignInAsync(
        User user,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var session = new UserSession
        {
            UserId = user.Id,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + Options.SessionLifetime,
            IpAddress = ipAddress,
            UserAgent = userAgent
        };

        await sessions.AddAsync(session, cancellationToken).ConfigureAwait(false);

        var refresh = OpaqueToken.Create();
        var entity = new RefreshToken
        {
            SessionId = session.Id,
            UserId = user.Id,
            TokenHash = refresh.Hash,
            CreatedAt = now,
            ExpiresAt = now + Options.RefreshTokenLifetime
        };

        await refreshTokens.AddAsync(entity, cancellationToken).ConfigureAwait(false);

        user.LastLoginAt = now;
        await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

        var access = accessTokens.Issue(user, session.Id);

        return AuthResult.Success(
            new AuthTokens(access.Value, access.ExpiresAt, refresh.PlainText, entity.ExpiresAt, session.Id),
            ToAuthenticatedUser(user, session.Id));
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

    private string BuildMagicLink(string token)
    {
        var baseUrl = Options.MagicLinkBaseUrl;
        var separator = baseUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?';

        return $"{baseUrl}{separator}token={Uri.EscapeDataString(token)}";
    }

    private bool IsDomainAllowed(string email)
    {
        var allowed = Options.AllowedEmailDomains;

        if (allowed.Count == 0)
        {
            return true;
        }

        var at = email.LastIndexOf('@');

        if (at < 0 || at == email.Length - 1)
        {
            return false;
        }

        var domain = email[(at + 1)..];

        return allowed.Contains(domain, StringComparer.OrdinalIgnoreCase);
    }

    private static AuthenticatedUser ToAuthenticatedUser(User user, Guid sessionId) =>
        new(user.Id, user.Email, user.DisplayName, user.Roles.ToArray(), sessionId);

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();
}
