namespace PMS.Application.Common.Abstractions;

/// <summary>
/// Hashes and verifies passwords. Implementations must be salted, slow and constant-time on verify.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Verifies a password against a stored hash. Returns <see langword="false"/> for malformed or
    /// empty hashes without throwing, and still performs fixed-cost work so unknown accounts are not
    /// distinguishable from wrong passwords by timing.
    /// </summary>
    bool Verify(string password, string hash);
}
