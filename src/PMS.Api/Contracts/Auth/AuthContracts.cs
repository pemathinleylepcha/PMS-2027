using System.ComponentModel.DataAnnotations;

namespace PMS.Api.Contracts.Auth;

/// <summary>Address to send a sign-in link to.</summary>
public sealed record StartEmailLoginRequest([Required, EmailAddress, MaxLength(320)] string Email);

/// <summary>The single-use token taken from the emailed link.</summary>
public sealed record VerifyEmailLinkRequest([Required, MaxLength(512)] string Token);

/// <summary>An external provider's ID token, exchanged for a PMS session.</summary>
public sealed record ExternalLoginRequest(
    [Required, MaxLength(64)] string Provider,
    [Required, MaxLength(8192)] string IdToken);

/// <summary>Refresh token submitted to <c>POST /api/auth/refresh</c> or <c>POST /api/auth/logout</c>.</summary>
public sealed record RefreshRequest([Required, MaxLength(512)] string RefreshToken);

/// <summary>Refresh token submitted to <c>POST /api/auth/logout</c>.</summary>
public sealed record LogoutRequest([Required, MaxLength(512)] string RefreshToken);

/// <summary>The bearer access token plus the refresh token that replaces it.</summary>
public sealed record AuthTokensResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId);

/// <summary>The signed-in principal.</summary>
public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    Guid SessionId);

/// <summary>Sign-in result: the token pair and the user it belongs to.</summary>
public sealed record LoginResponse(AuthTokensResponse Tokens, CurrentUserResponse User);

/// <summary>One active session belonging to the caller.</summary>
public sealed record SessionResponse(
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);

/// <summary>How many sessions "sign out everywhere" revoked.</summary>
public sealed record LogoutAllResponse(int RevokedSessions);

/// <summary>
/// Acknowledgement of a sign-in link request. Deliberately carries no information about whether the
/// address is provisioned, so the endpoint cannot be used to enumerate accounts.
/// </summary>
public sealed record StartEmailLoginResponse(string Message);
