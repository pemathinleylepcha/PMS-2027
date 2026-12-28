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
                FirstName = seed.FirstName,
                MiddleName = seed.MiddleName,
                LastName = seed.LastName,
                EmployeeNumber = seed.EmployeeNumber,
                Department = seed.Department,
                Designation = seed.Designation,
                Phone = seed.Phone,
                AssignedFormKey = seed.AssignedFormKey,
                MapperCode = seed.MapperCode,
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

        await LinkHierarchyAsync(now, cancellationToken).ConfigureAwait(false);

        var (formsCreated, formsSkipped) = await FormSeedRunner
            .SeedAsync(forms, cancellationToken)
            .ConfigureAwait(false);

        return new SeedResult(created, skipped, formsCreated, formsSkipped);
    }

    /// <summary>
    /// Resolves the reporting, appraiser and reviewer links in a second pass, once every row has an id.
    /// A link is only written when the target exists, so a partially seeded directory still loads.
    /// </summary>
    private async Task LinkHierarchyAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var all = await db.Users.ToListAsync(cancellationToken).ConfigureAwait(false);
        var byEmail = all.ToDictionary(user => user.NormalizedEmail, StringComparer.Ordinal);
        var changed = false;

        foreach (var seed in SeedData.Users)
        {
            if (!byEmail.TryGetValue(SeedData.Normalize(seed.Email), out var user))
            {
                continue;
            }

            if (Resolve(byEmail, seed.ReportsToEmail) is { } manager && user.ReportsToUserId != manager)
            {
                user.ReportsToUserId = manager;
                changed = true;
            }

            if (Resolve(byEmail, seed.AppraiserEmail) is { } appraiser && user.AppraiserUserId != appraiser)
            {
                user.AppraiserUserId = appraiser;
                changed = true;
            }

            if (Resolve(byEmail, seed.ReviewerEmail) is { } reviewer && user.ReviewerUserId != reviewer)
            {
                user.ReviewerUserId = reviewer;
                changed = true;
            }

            if (user.ModifiedAt is null && user.ReportsToUserId is not null)
            {
                user.ModifiedAt = now;
                user.ModifiedBy = SeedConstants.CreatedBy;
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static Guid? Resolve(Dictionary<string, User> byEmail, string? email) =>
        email is not null && byEmail.TryGetValue(SeedData.Normalize(email), out var user) ? user.Id : null;
}
