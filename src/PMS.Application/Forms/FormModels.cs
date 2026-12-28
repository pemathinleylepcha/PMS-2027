using System.Text.Json;

namespace PMS.Application.Forms;

/// <summary>Why a form operation did not succeed. Mapped to a status code and error code by the API.</summary>
public enum FormFailureReason
{
    NotFound = 0,
    NotPublished = 1,
    Immutable = 2,
    Conflict = 3,
    InvalidKey = 4,
    InvalidSchema = 5,
    InvalidSubmission = 6,
    InvalidUpload = 7
}

/// <summary>
/// Outcome of a form operation: either a value or a failure with a message and, for validation
/// failures, per-field errors.
/// </summary>
public sealed class FormResult<T>
    where T : class
{
    public FormResult(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        Value = value;
    }

    public FormResult(FormFailureReason failure, string message, IReadOnlyDictionary<string, string[]>? errors = null)
    {
        ArgumentNullException.ThrowIfNull(message);

        Failure = failure;
        Message = message;
        Errors = errors;
    }

    public T? Value { get; }

    public FormFailureReason? Failure { get; }

    public string? Message { get; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public bool Succeeded => Failure is null;
}

/// <summary>Creates a draft template. The schema is validated before anything is stored.</summary>
public sealed record CreateFormTemplateCommand(string Key, string Title, string Description, string SchemaJson);

/// <summary>Replaces the content of a draft template. Published templates are immutable.</summary>
public sealed record UpdateFormTemplateCommand(string Title, string Description, string SchemaJson);

/// <summary>Answers to store against a published template.</summary>
public sealed record SubmitFormCommand(
    Guid TemplateId,
    IReadOnlyDictionary<string, JsonElement> Data,
    Guid SubmittedByUserId,
    string SubmittedByEmail,
    bool RequireProof = true);

/// <summary>A template as it appears in a list.</summary>
public sealed record FormTemplateSummary(
    Guid Id,
    string Key,
    string Title,
    string Description,
    int Version,
    string Status,
    DateTimeOffset? PublishedAt,
    int FieldCount,
    DateTimeOffset CreatedAt);

/// <summary>A template including its configuration.</summary>
public sealed record FormTemplateDetail(
    Guid Id,
    string Key,
    string Title,
    string Description,
    int Version,
    string Status,
    string SchemaJson,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>A stored submission with the answers it was validated against.</summary>
public sealed record FormSubmissionDetail(
    Guid Id,
    Guid TemplateId,
    string TemplateKey,
    int TemplateVersion,
    Guid SubmittedByUserId,
    string SubmittedByEmail,
    string DataJson,
    DateTimeOffset SubmittedAt);

/// <summary>Uploads a proof file. The stream is read once and never buffered in memory whole.</summary>
public sealed record UploadFormFileCommand(
    Stream Content,
    string FileName,
    string ContentType,
    long Length,
    Guid UploadedByUserId,
    string UploadedByEmail);

/// <summary>An uploaded proof file as the API reports it.</summary>
public sealed record FormUploadDetail(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    Guid UploadedByUserId,
    string UploadedByEmail,
    DateTimeOffset UploadedAt);
