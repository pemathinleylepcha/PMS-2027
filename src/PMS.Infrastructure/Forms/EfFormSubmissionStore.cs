using Microsoft.EntityFrameworkCore;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Forms;

/// <summary>EF Core submission store.</summary>
public sealed class EfFormSubmissionStore(PmsDbContext db) : IFormSubmissionStore
{
    public async Task AddAsync(FormSubmission submission, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(submission);

        db.FormSubmissions.Add(submission);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<FormSubmission?> FindByIdAsync(Guid submissionId, CancellationToken cancellationToken) =>
        await db.FormSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(submission => submission.Id == submissionId, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<FormSubmission>> ListAsync(
        Guid? submittedByUserId,
        CancellationToken cancellationToken)
    {
        var query = db.FormSubmissions.AsNoTracking();

        if (submittedByUserId is not null)
        {
            query = query.Where(submission => submission.SubmittedByUserId == submittedByUserId);
        }

        var results = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        return results.OrderByDescending(submission => submission.SubmittedAt).ToArray();
    }
}
