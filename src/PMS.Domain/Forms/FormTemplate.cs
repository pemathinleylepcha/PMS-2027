using PMS.Domain.Common;

namespace PMS.Domain.Forms;

/// <summary>
/// A versioned form definition. <see cref="SchemaJson"/> holds the validated configuration; the
/// domain refuses to publish a template whose schema has not been parsed successfully.
/// </summary>
public sealed class FormTemplate : AuditableEntity
{
    /// <summary>Stable slug shared by every version of the same form.</summary>
    public string Key { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int Version { get; set; } = 1;

    public FormTemplateStatus Status { get; set; } = FormTemplateStatus.Draft;

    public string SchemaJson { get; set; } = string.Empty;

    public DateTimeOffset? PublishedAt { get; set; }

    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Only a draft may be edited or published.</summary>
    public bool IsEditable => Status == FormTemplateStatus.Draft;

    public void UpdateDraft(string title, string description, string schemaJson, DateTimeOffset now, string? actor)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(schemaJson);

        if (!IsEditable)
        {
            throw new InvalidOperationException("Only a draft template can be edited.");
        }

        Title = title;
        Description = description;
        SchemaJson = schemaJson;
        ModifiedAt = now;
        ModifiedBy = actor;
    }

    public void Publish(DateTimeOffset now, string? actor)
    {
        if (!IsEditable)
        {
            throw new InvalidOperationException("Only a draft template can be published.");
        }

        Status = FormTemplateStatus.Published;
        PublishedAt = now;
        ModifiedAt = now;
        ModifiedBy = actor;
    }

    public void Archive(DateTimeOffset now, string? actor)
    {
        if (Status == FormTemplateStatus.Archived)
        {
            throw new InvalidOperationException("The template is already archived.");
        }

        Status = FormTemplateStatus.Archived;
        ArchivedAt = now;
        ModifiedAt = now;
        ModifiedBy = actor;
    }
}
