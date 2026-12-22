using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Contracts.Auth;
using PMS.Application.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Sign-in, token rotation and session lifecycle. Credential and rotation rules live in
/// <see cref="IAuthService"/>; this controller only translates HTTP to those calls.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Exchanges email and password for a bearer access token and a refresh token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await auth.LoginAsync(
            new LoginCommand(request.Email, request.Password, ClientIpAddress(), UserAgent()),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return Failure(result.Failure!);
        }

        return Ok(new LoginResponse(ToTokens(result.Tokens!), ToUser(result.User!)));
    }

    /// <summary>Rotates a refresh token into a new token pair. The submitted token is single-use.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthTokensResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthTokensResponse>> RefreshAsync(
        RefreshRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await auth.RefreshAsync(
            new RefreshCommand(request.RefreshToken, ClientIpAddress(), UserAgent()),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return Failure(result.Failure!);
        }

        return Ok(ToTokens(result.Tokens!));
    }

    /// <summary>
    /// Revokes the session that owns the refresh token. Anonymous so a client with an expired access
    /// token can still sign out; unknown tokens are ignored.
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LogoutAsync(LogoutRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await auth.LogoutAsync(request.RefreshToken, cancellationToken).ConfigureAwait(false);

        return NoContent();
    }

    /// <summary>Revokes every active session for the caller, including the current one.</summary>
    [HttpPost("logout-all")]
    [Authorize]
    [ProducesResponseType<LogoutAllResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LogoutAllResponse>> LogoutAllAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var revoked = await auth.LogoutAllAsync(userId.Value, cancellationToken).ConfigureAwait(false);

        return Ok(new LogoutAllResponse(revoked));
    }

    /// <summary>Returns the caller's identity and the session the access token belongs to.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> MeAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var sessionId = User.GetSessionId();

        if (userId is null || sessionId is null)
        {
            return Unauthorized();
        }

        var user = await auth
            .GetUserAsync(userId.Value, sessionId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(ToUser(user));
    }

    /// <summary>Lists the caller's active sessions, flagging the one making the request.</summary>
    [HttpGet("sessions")]
    [Authorize]
    [ProducesResponseType<IReadOnlyList<SessionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SessionResponse>>> SessionsAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var sessionId = User.GetSessionId();

        if (userId is null || sessionId is null)
        {
            return Unauthorized();
        }

        var sessions = await auth
            .GetSessionsAsync(userId.Value, sessionId.Value, cancellationToken)
            .ConfigureAwait(false);

        return Ok(sessions
            .Select(session => new SessionResponse(
                session.Id,
                session.CreatedAt,
                session.LastSeenAt,
                session.ExpiresAt,
                session.IpAddress,
                session.UserAgent,
                session.IsCurrent))
            .ToArray());
    }

    private ObjectResult Failure(AuthFailure failure)
    {
        var statusCode = failure.Reason == AuthFailureReason.AccountDisabled
            ? StatusCodes.Status403Forbidden
            : StatusCodes.Status401Unauthorized;

        return Problem(
            title: "Authentication failed",
            detail: failure.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = failure.Reason.ToString() });
    }

    private static AuthTokensResponse ToTokens(AuthTokens tokens) =>
        new(
            tokens.AccessToken,
            "Bearer",
            tokens.AccessTokenExpiresAt,
            tokens.RefreshToken,
            tokens.RefreshTokenExpiresAt,
            tokens.SessionId);

    private static CurrentUserResponse ToUser(AuthenticatedUser user) =>
        new(user.Id, user.Email, user.DisplayName, user.Roles, user.SessionId);

    private string? ClientIpAddress() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? UserAgent()
    {
        var value = Request.Headers.UserAgent.ToString();

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
