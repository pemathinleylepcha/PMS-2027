using System.Collections.Concurrent;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Forms;

/// <summary>Process-local submission store, the default so a local run needs no database.</summary>
public sealed class InMemoryFormSubmissionStore : IFormSubmissionStore
{
    private readonly ConcurrentDictionary<Guid, FormSubmission> _submissions = new();

    public Task AddAsync(FormSubmission submission, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(submission);

        _submissions[submission.Id] = submission;

        return Task.CompletedTask;
    }

    public Task<FormSubmission?> FindByIdAsync(Guid submissionId, CancellationToken cancellationToken) =>
        Task.FromResult(_submissions.GetValueOrDefault(submissionId));

    public Task<IReadOnlyList<FormSubmission>> ListAsync(
        IReadOnlyCollection<Guid>? submittedByUserIds,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<FormSubmission> all = _submissions.Values
            .Where(submission => submittedByUserIds is null || submittedByUserIds.Contains(submission.SubmittedByUserId))
            .OrderByDescending(submission => submission.SubmittedAt)
            .ToArray();

        return Task.FromResult(all);
    }
}
