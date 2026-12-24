using System.Collections.Concurrent;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Forms;

/// <summary>Process-local upload metadata store, the default so a local run needs no database.</summary>
public sealed class InMemoryFormUploadStore : IFormUploadStore
{
    private readonly ConcurrentDictionary<Guid, FormUpload> _uploads = new();

    public Task AddAsync(FormUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);

        _uploads[upload.Id] = upload;

        return Task.CompletedTask;
    }

    public Task<FormUpload?> FindByIdAsync(Guid uploadId, CancellationToken cancellationToken) =>
        Task.FromResult(_uploads.GetValueOrDefault(uploadId));

    public Task<IReadOnlyList<FormUpload>> ListAsync(Guid? uploadedByUserId, CancellationToken cancellationToken)
    {
        IReadOnlyList<FormUpload> all = _uploads.Values
            .Where(upload => uploadedByUserId is null || upload.UploadedByUserId == uploadedByUserId)
            .OrderByDescending(upload => upload.UploadedAt)
            .ToArray();

        return Task.FromResult(all);
    }
}
