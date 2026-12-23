namespace PMS.Infrastructure.Authentication;

/// <summary>
/// One external OAuth/OIDC provider. A provider is only usable when <see cref="Authority"/> and
/// <see cref="ClientId"/> are both set, so an unconfigured provider is rejected rather than trusted.
/// </summary>
public sealed class ExternalProviderOptions
{
    /// <summary>Provider key used in the route, e.g. <c>google</c> or <c>microsoft</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>OIDC authority that publishes the discovery document and signing keys.</summary>
    public string? Authority { get; set; }

    /// <summary>Expected <c>aud</c> claim — the application's client id at the provider.</summary>
    public string? ClientId { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Name)
        && !string.IsNullOrWhiteSpace(Authority)
        && !string.IsNullOrWhiteSpace(ClientId);
}

/// <summary>All configured external providers, bound from <c>ExternalProviders</c>.</summary>
public sealed class ExternalProvidersOptions
{
    public const string SectionName = "ExternalProviders";

    public List<ExternalProviderOptions> Providers { get; set; } = [];
}
