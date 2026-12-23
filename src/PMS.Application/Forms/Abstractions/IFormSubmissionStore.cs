using PMS.Domain.Forms;

namespace PMS.Application.Forms.Abstractions;

/// <summary>Read/write access to submitted answers.</summary>
public interface IFormSubmissionStore
{
    Task AddAsync(FormSubmission submission, CancellationToken cancellationToken);

    Task<FormSubmission?> FindByIdAsync(Guid submissionId, CancellationToken cancellationToken);

    /// <summary>
    /// Submissions newest first. When <paramref name="submittedByUserId"/> is set only that user's
    /// submissions are returned; <see langword="null"/> returns every submission.
    /// </summary>
    Task<IReadOnlyList<FormSubmission>> ListAsync(Guid? submittedByUserId, CancellationToken cancellationToken);
}
