using PMS.Domain.Common;

namespace PMS.Domain.Forms;

/// <summary>
/// One submitted set of answers. The template key and version are copied onto the submission so a
/// later template change cannot reinterpret what was submitted.
/// </summary>
public sealed class FormSubmission : Entity
{
    public Guid TemplateId { get; set; }

    public string TemplateKey { get; set; } = string.Empty;

    public int TemplateVersion { get; set; }

    public Guid SubmittedByUserId { get; set; }

    public string SubmittedByEmail { get; set; } = string.Empty;

    /// <summary>Validated answers as a JSON object keyed by field name.</summary>
    public string DataJson { get; set; } = string.Empty;

    public DateTimeOffset SubmittedAt { get; set; }
}
