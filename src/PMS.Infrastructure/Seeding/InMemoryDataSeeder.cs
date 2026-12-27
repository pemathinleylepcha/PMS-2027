using PMS.Application.Common.Abstractions;
using PMS.Application.Forms;
using PMS.Application.Identity.Abstractions;
using PMS.Application.Seeding;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Seeding;

/// <summary>
/// Seeds the in-memory stores. Used while the application runs on the placeholder stores, and by
/// integration tests, which never touch a database.
/// </summary>
public sealed class InMemoryDataSeeder(IUserStore users, IFormService forms, IClock clock) : IDataSeeder
{
    public async Task<SeedResult> SeedAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var created = 0;
        var skipped = 0;

        foreach (var seed in SeedData.Users)
        {
            var normalizedEmail = SeedData.Normalize(seed.Email);

            if (await users.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false)
                is not null)
            {
                skipped++;
                continue;
            }

            await users.AddAsync(
                new User
                {
                    Email = seed.Email,
                    NormalizedEmail = normalizedEmail,
                    DisplayName = seed.DisplayName,
                    IsActive = true,
                    Roles = [.. seed.Roles],
                    CreatedAt = now,
                    CreatedBy = SeedConstants.CreatedBy
                },
                cancellationToken).ConfigureAwait(false);

            created++;
        }

        var (formsCreated, formsSkipped) = await FormSeedRunner
            .SeedAsync(forms, cancellationToken)
            .ConfigureAwait(false);

        return new SeedResult(created, skipped, formsCreated, formsSkipped);
    }
}
