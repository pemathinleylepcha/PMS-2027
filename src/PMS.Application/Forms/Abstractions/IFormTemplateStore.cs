using PMS.Domain.Forms;

namespace PMS.Application.Forms.Abstractions;

/// <summary>Read/write access to form templates. Backed by the in-memory store or by EF Core.</summary>
public interface IFormTemplateStore
{
    /// <summary>
    /// Templates ordered by key then version. Published templates only unless
    /// <paramref name="includeUnpublished"/> is set, which is an administrator view.
    /// </summary>
    Task<IReadOnlyList<FormTemplate>> ListAsync(bool includeUnpublished, CancellationToken cancellationToken);

    Task<FormTemplate?> FindByIdAsync(Guid templateId, CancellationToken cancellationToken);

    /// <summary>True when the key and version pair is already taken.</summary>
    Task<bool> ExistsAsync(string key, int version, CancellationToken cancellationToken);

    Task AddAsync(FormTemplate formTemplate, CancellationToken cancellationToken);

    Task UpdateAsync(FormTemplate formTemplate, CancellationToken cancellationToken);
}
