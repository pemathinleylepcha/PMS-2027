using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace PMS.Application.Identity;

/// <summary>SHA-256 hashing for opaque tokens. Only hashes are persisted, never the token itself.</summary>
public static class TokenHash
{
    public static string Compute(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

/// <summary>
/// A freshly generated opaque token: the value handed to the client and the hash stored server-side.
/// Used for both refresh tokens and single-use sign-in links.
/// </summary>
public sealed record OpaqueToken(string PlainText, string Hash)
{
    /// <summary>Creates a 256-bit random token encoded as base64url.</summary>
    public static OpaqueToken Create()
    {
        var plainText = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

        return new OpaqueToken(plainText, TokenHash.Compute(plainText));
    }
}
