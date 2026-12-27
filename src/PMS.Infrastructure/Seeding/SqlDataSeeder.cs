using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Abstractions;
using PMS.Application.Forms;
using PMS.Application.Seeding;
using PMS.Domain.Identity;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Seeding;

/// <summary>
/// Seeds the relational store through <see cref="PmsDbContext"/>. Existing rows are read in one query
/// and skipped by normalised email, so a second run inserts nothing.
/// </summary>
public sealed class SqlDataSeeder(PmsDbContext db, IFormService forms, IClock clock) : IDataSeeder
{
    public async Task<SeedResult> SeedAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existing = await db.Users
            .AsNoTracking()
            .Select(user => user.NormalizedEmail)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var known = new HashSet<string>(existing, StringComparer.Ordinal);
        var now = clock.UtcNow;
        var created = 0;
        var skipped = 0;

        foreach (var seed in SeedData.Users)
        {
            var normalizedEmail = SeedData.Normalize(seed.Email);

            if (!known.Add(normalizedEmail))
            {
                skipped++;
                continue;
            }

            db.Users.Add(new User
            {
                Email = seed.Email,
                NormalizedEmail = normalizedEmail,
                DisplayName = seed.DisplayName,
                IsActive = true,
                Roles = [.. seed.Roles],
                CreatedAt = now,
                CreatedBy = SeedConstants.CreatedBy
            });

            created++;
        }

        if (created > 0)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var (formsCreated, formsSkipped) = await FormSeedRunner
            .SeedAsync(forms, cancellationToken)
            .ConfigureAwait(false);

        return new SeedResult(created, skipped, formsCreated, formsSkipped);
    }
}
