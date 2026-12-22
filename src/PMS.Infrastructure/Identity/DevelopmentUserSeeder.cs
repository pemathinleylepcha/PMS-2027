using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Identity;

/// <summary>
/// Seeds one account per PMS role so local development and integration tests can sign in before a real
/// identity store exists. Development only — never call this from a non-development environment.
/// </summary>
public static class DevelopmentUserSeeder
{
    /// <summary>
    /// Local-only fixture password. Override with <c>Auth:SeedPassword</c>; it is not a production secret
    /// and the accounts it protects exist only in the in-memory store.
    /// </summary>
    public const string DefaultPassword = "Pms!Dev2027";

    private static readonly (string Email, string DisplayName, string[] Roles)[] SeedUsers =
    [
        ("faculty@pms.local", "Faculty Member", [PmsRoles.Faculty]),
        ("hod@pms.local", "Head of Department", [PmsRoles.Hod]),
        ("dean@pms.local", "Dean, SMIMS", [PmsRoles.Dean]),
        ("hr@pms.local", "HR Officer", [PmsRoles.Hr]),
        ("vc@pms.local", "Vice Chancellor", [PmsRoles.ViceChancellor]),
        ("admin@pms.local", "Administrator", [PmsRoles.Administrator])
    ];

    /// <summary>Creates any missing seed accounts and returns the emails that were added.</summary>
    public static async Task<IReadOnlyList<string>> SeedAsync(
        IUserStore users,
        IPasswordHasher passwordHasher,
        string password,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var passwordHash = passwordHasher.Hash(password);
        var added = new List<string>();

        foreach (var (email, displayName, roles) in SeedUsers)
        {
            var normalizedEmail = email.ToUpperInvariant();

            if (await users.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false)
                is not null)
            {
                continue;
            }

            await users.AddAsync(
                new User
                {
                    Email = email,
                    NormalizedEmail = normalizedEmail,
                    DisplayName = displayName,
                    PasswordHash = passwordHash,
                    IsActive = true,
                    Roles = [.. roles]
                },
                cancellationToken).ConfigureAwait(false);

            added.Add(email);
        }

        return added;
    }
}
