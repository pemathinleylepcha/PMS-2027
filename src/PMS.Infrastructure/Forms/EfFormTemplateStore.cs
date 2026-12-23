using Microsoft.EntityFrameworkCore;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Forms;

/// <summary>EF Core template store. Reads are no-tracking; writes go through the unit of work.</summary>
public sealed class EfFormTemplateStore(PmsDbContext db) : IFormTemplateStore
{
    public async Task<IReadOnlyList<FormTemplate>> ListAsync(bool includeUnpublished, CancellationToken cancellationToken)
    {
        var query = db.FormTemplates.AsNoTracking();

        if (!includeUnpublished)
        {
            query = query.Where(template => template.Status == FormTemplateStatus.Published);
        }

        return await query
            .OrderBy(template => template.Key)
            .ThenByDescending(template => template.Version)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<FormTemplate?> FindByIdAsync(Guid templateId, CancellationToken cancellationToken) =>
        await db.FormTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(template => template.Id == templateId, cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> ExistsAsync(string key, int version, CancellationToken cancellationToken) =>
        await db.FormTemplates
            .AsNoTracking()
            .AnyAsync(template => template.Key == key && template.Version == version, cancellationToken)
            .ConfigureAwait(false);

    public async Task AddAsync(FormTemplate formTemplate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(formTemplate);

        db.FormTemplates.Add(formTemplate);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(FormTemplate formTemplate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(formTemplate);

        db.FormTemplates.Update(formTemplate);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
