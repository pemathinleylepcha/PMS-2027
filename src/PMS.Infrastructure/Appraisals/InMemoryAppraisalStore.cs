using System.Collections.Concurrent;
using PMS.Application.Appraisals.Abstractions;
using PMS.Domain.Appraisals;

namespace PMS.Infrastructure.Appraisals;

/// <summary>Process-local appraisal store, the default so a local run needs no database.</summary>
public sealed class InMemoryAppraisalStore : IAppraisalStore
{
    private readonly ConcurrentDictionary<Guid, Appraisal> _appraisals = new();

    public Task AddAsync(Appraisal appraisal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(appraisal);

        _appraisals[appraisal.Id] = appraisal;

        return Task.CompletedTask;
    }

    public Task<Appraisal?> FindByIdAsync(Guid appraisalId, CancellationToken cancellationToken) =>
        Task.FromResult(_appraisals.GetValueOrDefault(appraisalId));

    public Task UpdateAsync(Appraisal appraisal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(appraisal);

        _appraisals[appraisal.Id] = appraisal;

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Appraisal>> ListAsync(
        Guid? facultyUserId,
        Guid? appraiserUserId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Appraisal> all = _appraisals.Values
            .Where(item => facultyUserId is null || item.FacultyUserId == facultyUserId)
            .Where(item => appraiserUserId is null || item.AppraiserUserId == appraiserUserId)
            .OrderByDescending(item => item.CreatedAt)
            .ToArray();

        return Task.FromResult(all);
    }
}
