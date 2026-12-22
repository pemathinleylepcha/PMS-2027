namespace PMS.Infrastructure.Authentication;

/// <summary>
/// JWT bearer settings. When <see cref="SigningKey"/> is absent the API still denies every token,
/// which keeps the default posture "deny by default" until real credentials are configured.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string? Issuer { get; set; }

    public string? Audience { get; set; }

    /// <summary>Symmetric signing key. Supply via secret store or user-secrets, never source control.</summary>
    public string? SigningKey { get; set; }

    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromSeconds(30);
}
