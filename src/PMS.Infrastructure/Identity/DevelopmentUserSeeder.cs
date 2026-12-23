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
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(users);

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
                    IsActive = true,
                    Roles = [.. roles]
                },
                cancellationToken).ConfigureAwait(false);

            added.Add(email);
        }

        return added;
    }
}
