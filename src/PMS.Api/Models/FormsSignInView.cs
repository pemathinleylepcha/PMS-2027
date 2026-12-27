namespace PMS.Api.Models;

/// <summary>State of the sign-in page: the address form, or the confirmation that a link was sent.</summary>
public sealed record FormsSignInView(string? ReturnUrl);

/// <summary>A sign-in link that could not be exchanged for a session.</summary>
public sealed record FormsSignInFailedView(string Message);
