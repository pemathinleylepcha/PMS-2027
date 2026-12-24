using PMS.Domain.Forms;

namespace PMS.Application.Forms.Abstractions;

/// <summary>Read/write access to uploaded proof files.</summary>
public interface IFormUploadStore
{
    Task AddAsync(FormUpload upload, CancellationToken cancellationToken);

    Task<FormUpload?> FindByIdAsync(Guid uploadId, CancellationToken cancellationToken);

    /// <summary>Uploads newest first, for one user or for every user when the id is null.</summary>
    Task<IReadOnlyList<FormUpload>> ListAsync(Guid? uploadedByUserId, CancellationToken cancellationToken);
}

/// <summary>
/// Writes upload bytes somewhere the web server does not serve. Kept separate from the metadata store so
/// a database-backed deployment can still keep files on disk or in object storage.
/// </summary>
public interface IFormFileStorage
{
    /// <summary>Stores the stream under a generated name and returns that name.</summary>
    Task<string> SaveAsync(Stream content, string storedName, CancellationToken cancellationToken);

    /// <summary>Opens a stored file for reading, or null when it is missing.</summary>
    Task<Stream?> OpenReadAsync(string storedName, CancellationToken cancellationToken);

    Task DeleteAsync(string storedName, CancellationToken cancellationToken);
}
