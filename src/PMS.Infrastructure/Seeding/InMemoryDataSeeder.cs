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
        var byEmail = new Dictionary<string, User>(StringComparer.Ordinal);

        foreach (var seed in SeedData.Users)
        {
            var normalizedEmail = SeedData.Normalize(seed.Email);
            var existing = await users
                .FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null)
            {
                byEmail[normalizedEmail] = existing;
                skipped++;
                continue;
            }

            var user = new User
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
            };

            await users.AddAsync(user, cancellationToken).ConfigureAwait(false);

            byEmail[normalizedEmail] = user;
            created++;
        }

        await LinkHierarchyAsync(byEmail, now, cancellationToken).ConfigureAwait(false);

        var (formsCreated, formsSkipped) = await FormSeedRunner
            .SeedAsync(forms, cancellationToken)
            .ConfigureAwait(false);

        return new SeedResult(created, skipped, formsCreated, formsSkipped);
    }

    /// <summary>
    /// Resolves the reporting, appraiser and reviewer links in a second pass. A link is only written when
    /// the target exists, so a partially seeded directory still loads.
    /// </summary>
    private async Task LinkHierarchyAsync(
        Dictionary<string, User> byEmail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var seed in SeedData.Users)
        {
            if (!byEmail.TryGetValue(SeedData.Normalize(seed.Email), out var user))
            {
                continue;
            }

            var changed = false;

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

            if (!changed)
            {
                continue;
            }

            user.ModifiedAt = now;
            user.ModifiedBy = SeedConstants.CreatedBy;

            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Guid? Resolve(Dictionary<string, User> byEmail, string? email) =>
        email is not null && byEmail.TryGetValue(SeedData.Normalize(email), out var user) ? user.Id : null;
}
