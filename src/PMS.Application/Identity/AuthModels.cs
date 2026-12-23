namespace PMS.Application.Identity;

/// <summary>Why an authentication attempt was refused. Mapped to a safe message at the API boundary.</summary>
public enum AuthFailureReason
{
    InvalidCredentials,
    AccountDisabled,
    InvalidToken,
    TokenExpired,
    TokenRevoked,
    SessionExpired,
    ProviderNotSupported
}

/// <summary>A refused authentication attempt.</summary>
public sealed record AuthFailure(AuthFailureReason Reason, string Message);

/// <summary>The token pair returned by sign-in and refresh.</summary>
public sealed record AuthTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId);

/// <summary>The authenticated principal as the API exposes it.</summary>
public sealed record AuthenticatedUser(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    Guid SessionId);

/// <summary>Outcome of a sign-in or refresh: either a token pair plus user, or a failure.</summary>
public sealed record AuthResult(AuthTokens? Tokens, AuthenticatedUser? User, AuthFailure? Failure)
{
    public bool Succeeded => Failure is null;

    public static AuthResult Success(AuthTokens tokens, AuthenticatedUser user) => new(tokens, user, null);

    public static AuthResult Fail(AuthFailureReason reason, string message) =>
        new(null, null, new AuthFailure(reason, message));
}

/// <summary>A request for a sign-in link, plus the context it was requested from.</summary>
public sealed record StartEmailLoginCommand(string Email, string? IpAddress, string? UserAgent);

/// <summary>Exchange of an emailed link token for a session.</summary>
public sealed record VerifyEmailLinkCommand(string Token, string? IpAddress, string? UserAgent);

/// <summary>Exchange of an external provider's ID token for a session.</summary>
public sealed record ExternalLoginCommand(
    string Provider,
    string IdToken,
    string? IpAddress,
    string? UserAgent);

/// <summary>A refresh request plus request context.</summary>
public sealed record RefreshCommand(string RefreshToken, string? IpAddress, string? UserAgent);

/// <summary>One active session as listed to its owner.</summary>
public sealed record SessionInfo(
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);
