using System.ComponentModel.DataAnnotations;

namespace PMS.Api.Contracts.Auth;

/// <summary>Credentials submitted to <c>POST /api/auth/login</c>.</summary>
public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(320)] string Email,
    [Required, MinLength(8), MaxLength(256)] string Password);

/// <summary>Refresh token submitted to <c>POST /api/auth/refresh</c>.</summary>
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

/// <summary>Login result: the token pair and the user it belongs to.</summary>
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
