using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using PMS.Application.Common.Abstractions;

namespace PMS.Infrastructure.Authentication;

/// <summary>
/// Validates external provider ID tokens against the provider's published OIDC metadata: signature,
/// issuer, audience and lifetime. Discovery documents are cached per authority.
/// </summary>
public sealed class OidcExternalIdentityValidator(IOptions<ExternalProvidersOptions> options)
    : IExternalIdentityValidator
{
    private readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> _managers =
        new(StringComparer.OrdinalIgnoreCase);

    public async Task<ExternalIdentity?> ValidateAsync(
        string provider,
        string idToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var configured = options.Value.Providers
            .FirstOrDefault(candidate =>
                candidate.IsConfigured
                && string.Equals(candidate.Name, provider, StringComparison.OrdinalIgnoreCase));

        if (configured is null)
        {
            return null;
        }

        try
        {
            var manager = _managers.GetOrAdd(configured.Authority!, authority =>
                new ConfigurationManager<OpenIdConnectConfiguration>(
                    $"{authority.TrimEnd('/')}/.well-known/openid-configuration",
                    new OpenIdConnectConfigurationRetriever()));

            var configuration = await manager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);

            var result = await new JsonWebTokenHandler().ValidateTokenAsync(
                idToken,
                new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = configuration.Issuer,
                    ValidateAudience = true,
                    ValidAudience = configured.ClientId,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKeys = configuration.SigningKeys,
                    ClockSkew = TimeSpan.FromMinutes(2)
                }).ConfigureAwait(false);

            if (!result.IsValid)
            {
                return null;
            }

            var claims = result.ClaimsIdentity;

            var subject = claims.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(subject))
            {
                return null;
            }

            var email = claims.FindFirst("email")?.Value;
            var emailVerified = string.Equals(
                claims.FindFirst("email_verified")?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase);

            return new ExternalIdentity(
                configured.Name,
                subject,
                email,
                emailVerified,
                claims.FindFirst("name")?.Value);
        }
        catch (Exception exception) when (exception is SecurityTokenException
            or InvalidOperationException
            or IOException
            or HttpRequestException
            or TaskCanceledException)
        {
            // An unverifiable token is a failed sign-in, not a server fault.
            return null;
        }
    }
}
