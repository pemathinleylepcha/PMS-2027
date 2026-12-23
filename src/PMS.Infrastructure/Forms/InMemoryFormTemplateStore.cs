using System.Collections.Concurrent;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;

namespace PMS.Infrastructure.Forms;

/// <summary>
/// Process-local template store, the default so a local run needs no database. It holds object
/// references, so <see cref="UpdateAsync"/> is effectively a no-op.
/// </summary>
public sealed class InMemoryFormTemplateStore : IFormTemplateStore
{
    private readonly ConcurrentDictionary<Guid, FormTemplate> _templates = new();

    public Task<IReadOnlyList<FormTemplate>> ListAsync(bool includeUnpublished, CancellationToken cancellationToken)
    {
        IReadOnlyList<FormTemplate> all = _templates.Values
            .Where(template => includeUnpublished || template.Status == FormTemplateStatus.Published)
            .OrderBy(template => template.Key, StringComparer.Ordinal)
            .ThenByDescending(template => template.Version)
            .ToArray();

        return Task.FromResult(all);
    }

    public Task<FormTemplate?> FindByIdAsync(Guid templateId, CancellationToken cancellationToken) =>
        Task.FromResult(_templates.GetValueOrDefault(templateId));

    public Task<bool> ExistsAsync(string key, int version, CancellationToken cancellationToken) =>
        Task.FromResult(_templates.Values.Any(template =>
            string.Equals(template.Key, key, StringComparison.Ordinal) && template.Version == version));

    public Task AddAsync(FormTemplate formTemplate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(formTemplate);

        _templates[formTemplate.Id] = formTemplate;

        return Task.CompletedTask;
    }

    public Task UpdateAsync(FormTemplate formTemplate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(formTemplate);

        _templates[formTemplate.Id] = formTemplate;

        return Task.CompletedTask;
    }
}
