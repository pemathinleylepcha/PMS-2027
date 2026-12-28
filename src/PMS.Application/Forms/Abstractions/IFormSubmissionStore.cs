using PMS.Domain.Forms;

namespace PMS.Application.Forms.Abstractions;

/// <summary>Read/write access to submitted answers.</summary>
public interface IFormSubmissionStore
{
    Task AddAsync(FormSubmission submission, CancellationToken cancellationToken);

    Task<FormSubmission?> FindByIdAsync(Guid submissionId, CancellationToken cancellationToken);

    /// <summary>
    /// Submissions newest first. When <paramref name="submittedByUserIds"/> is set only submissions by
    /// those users are returned; <see langword="null"/> returns every submission.
    /// </summary>
    Task<IReadOnlyList<FormSubmission>> ListAsync(
        IReadOnlyCollection<Guid>? submittedByUserIds,
        CancellationToken cancellationToken);
}
