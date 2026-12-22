using PMS.Domain.Identity;

namespace PMS.Application.Common.Abstractions;

/// <summary>Issues signed bearer access tokens for an authenticated user and session.</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Guid sessionId);
}

/// <summary>A signed access token and the instant it stops being valid.</summary>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
