using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Models;
using PMS.Application.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Browser sign-in for the server-rendered pages. It reuses the passwordless link flow: the address form
/// asks <see cref="IAuthService"/> for a link, and the emailed token is exchanged for a cookie here.
/// Every response is the same whether or not the address is provisioned, so the page cannot be used to
/// discover accounts.
/// </summary>
[AllowAnonymous]
[Route("forms/sign-in")]
public sealed class FormsSignInController(IAuthService auth) : Controller
{
    /// <summary>Shows the address form.</summary>
    [HttpGet("")]
    public IActionResult Index(string? returnUrl) => View(new FormsSignInView(returnUrl));

    /// <summary>Requests a sign-in link and always reports that one is on its way.</summary>
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartAsync(
        string? email,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError(nameof(email), "Enter the address your PMS account uses.");

            return View("Index", new FormsSignInView(returnUrl));
        }

        await auth.StartEmailLoginAsync(
            new StartEmailLoginCommand(email.Trim(), ClientIpAddress(), UserAgent()),
            cancellationToken).ConfigureAwait(false);

        return View("Sent", new FormsSignInView(returnUrl));
    }

    /// <summary>Exchanges the emailed token for a cookie and returns the browser to where it started.</summary>
    [HttpGet("complete")]
    public async Task<IActionResult> CompleteAsync(
        string? token,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return View("Failed", new FormsSignInFailedView("The sign-in link is missing its token."));
        }

        var result = await auth.VerifyEmailLinkAsync(
            new VerifyEmailLinkCommand(token, ClientIpAddress(), UserAgent()),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.User is null)
        {
            return View(
                "Failed",
                new FormsSignInFailedView(result.Failure?.Message ?? "The sign-in link is not valid."));
        }

        await HttpContext.SignInAsync(
            PmsCookieDefaults.Scheme,
            ToPrincipal(result.User),
            new AuthenticationProperties { IsPersistent = true }).ConfigureAwait(false);

        return LocalRedirect(SafeReturnUrl(returnUrl));
    }

    /// <summary>Clears the cookie. POST only, so a link cannot end a session.</summary>
    [HttpPost("/forms/sign-out")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SignOutAsync()
    {
        await HttpContext.SignOutAsync(PmsCookieDefaults.Scheme).ConfigureAwait(false);

        return LocalRedirect("/forms");
    }

    /// <summary>
    /// Builds the cookie principal with the same claim names the bearer token uses, so
    /// <see cref="ClaimsPrincipalExtensions"/> reads either kind of principal unchanged.
    /// </summary>
    private static ClaimsPrincipal ToPrincipal(AuthenticatedUser user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.DisplayName),
            new("sid", user.SessionId.ToString())
        };

        claims.AddRange(user.Roles.Select(role => new Claim("role", role)));

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, PmsCookieDefaults.Scheme, "name", "role"));
    }

    /// <summary>Only a local path is accepted, so the link cannot bounce the browser to another site.</summary>
    private static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? returnUrl
            : "/forms";

    private string? ClientIpAddress() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? UserAgent()
    {
        var value = Request.Headers.UserAgent.ToString();

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
