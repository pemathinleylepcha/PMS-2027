namespace PMS.Application.Identity;

/// <summary>Why an authentication attempt was refused. Mapped to a safe message at the API boundary.</summary>
public enum AuthFailureReason
{
    InvalidCredentials,
    AccountDisabled,
    InvalidToken,
    TokenExpired,
    TokenRevoked,
    SessionExpired
}

/// <summary>A refused authentication attempt.</summary>
public sealed record AuthFailure(AuthFailureReason Reason, string Message);

/// <summary>The token pair returned by login and refresh.</summary>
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

/// <summary>Outcome of a login or refresh: either a token pair plus user, or a failure.</summary>
public sealed record AuthResult(AuthTokens? Tokens, AuthenticatedUser? User, AuthFailure? Failure)
{
    public bool Succeeded => Failure is null;

    public static AuthResult Success(AuthTokens tokens, AuthenticatedUser user) => new(tokens, user, null);

    public static AuthResult Fail(AuthFailureReason reason, string message) =>
        new(null, null, new AuthFailure(reason, message));
}

/// <summary>Credentials plus request context captured at sign-in.</summary>
public sealed record LoginCommand(string Email, string Password, string? IpAddress, string? UserAgent);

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
