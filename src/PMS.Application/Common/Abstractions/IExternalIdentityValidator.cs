namespace PMS.Application.Common.Abstractions;

/// <summary>
/// An identity proven by an external OAuth/OIDC provider. <see cref="Subject"/> is the provider's stable
/// user id and is the only value safe to key on; <see cref="Email"/> may change.
/// </summary>
public sealed record ExternalIdentity(
    string Provider,
    string Subject,
    string? Email,
    bool EmailVerified,
    string? DisplayName);

/// <summary>
/// Validates an external provider's ID token. Implementations must verify the signature against the
/// provider's published keys, plus issuer, audience and lifetime — never trust an unverified payload.
/// </summary>
public interface IExternalIdentityValidator
{
    /// <summary>
    /// Returns the identity, or <see langword="null"/> when the provider is unknown, disabled or the
    /// token fails validation. Never throws for an invalid token.
    /// </summary>
    Task<ExternalIdentity?> ValidateAsync(string provider, string idToken, CancellationToken cancellationToken);
}
