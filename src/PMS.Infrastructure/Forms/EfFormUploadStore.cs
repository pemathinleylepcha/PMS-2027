using Microsoft.EntityFrameworkCore;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Forms;

/// <summary>EF Core upload metadata store.</summary>
public sealed class EfFormUploadStore(PmsDbContext db) : IFormUploadStore
{
    public async Task AddAsync(FormUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);

        db.FormUploads.Add(upload);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<FormUpload?> FindByIdAsync(Guid uploadId, CancellationToken cancellationToken) =>
        await db.FormUploads
            .AsNoTracking()
            .FirstOrDefaultAsync(upload => upload.Id == uploadId, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<FormUpload>> ListAsync(
        Guid? uploadedByUserId,
        CancellationToken cancellationToken)
    {
        var query = db.FormUploads.AsNoTracking();

        if (uploadedByUserId is not null)
        {
            query = query.Where(upload => upload.UploadedByUserId == uploadedByUserId);
        }

        var results = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        return results.OrderByDescending(upload => upload.UploadedAt).ToArray();
    }
}
