using PMS.Domain.Appraisals;

namespace PMS.Application.Appraisals.Abstractions;

/// <summary>Read/write access to appraisals. Backed by the in-memory store for now.</summary>
public interface IAppraisalStore
{
    Task AddAsync(Appraisal appraisal, CancellationToken cancellationToken);

    Task<Appraisal?> FindByIdAsync(Guid appraisalId, CancellationToken cancellationToken);

    Task UpdateAsync(Appraisal appraisal, CancellationToken cancellationToken);

    /// <summary>
    /// Appraisals newest first. When <paramref name="facultyUserId"/> is set only that faculty member's
    /// appraisals are returned; when <paramref name="appraiserUserId"/> is set only the ones assigned to
    /// that appraiser. Both null returns every appraisal.
    /// </summary>
    Task<IReadOnlyList<Appraisal>> ListAsync(
        Guid? facultyUserId,
        Guid? appraiserUserId,
        CancellationToken cancellationToken);
}
