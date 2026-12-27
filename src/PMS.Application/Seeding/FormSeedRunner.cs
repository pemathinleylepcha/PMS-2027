using PMS.Application.Forms;

namespace PMS.Application.Seeding;

/// <summary>
/// Seeds the master appraisal form and its ten variants through <see cref="IFormService"/>, so both the
/// in-memory and SQL seeders create identical templates. Idempotent by template key: a variant that
/// already exists is skipped, never duplicated.
/// </summary>
public static class FormSeedRunner
{
    /// <summary>Recorded as the actor for every seeded template, matching the user seeder.</summary>
    public const string Actor = "seed";

    /// <summary>
    /// Creates any missing variant and publishes it. Returns how many were created and skipped.
    /// </summary>
    public static async Task<(int Created, int Skipped)> SeedAsync(
        IFormService forms,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(forms);

        var existing = await forms
            .ListTemplatesAsync(includeUnpublished: true, cancellationToken)
            .ConfigureAwait(false);

        var known = new HashSet<string>(existing.Select(template => template.Key), StringComparer.Ordinal);
        var created = 0;
        var skipped = 0;

        foreach (var (variant, schemaJson) in SeedForms.All)
        {
            if (!known.Add(variant.Key))
            {
                skipped++;
                continue;
            }

            var result = await forms
                .CreateTemplateAsync(
                    new CreateFormTemplateCommand(variant.Key, variant.Title, variant.Description, schemaJson),
                    Actor,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!result.Succeeded || result.Value is null)
            {
                skipped++;
                continue;
            }

            await forms
                .PublishTemplateAsync(result.Value.Id, Actor, cancellationToken)
                .ConfigureAwait(false);

            created++;
        }

        return (created, skipped);
    }
}
