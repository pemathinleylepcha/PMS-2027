using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace PMS.Api.Contracts.Forms;

/// <summary>A form template as it appears in a list.</summary>
public sealed record FormTemplateSummaryResponse(
    Guid Id,
    string Key,
    string Title,
    string Description,
    int Version,
    string Status,
    DateTimeOffset? PublishedAt,
    int FieldCount,
    DateTimeOffset CreatedAt);

/// <summary>A form template including the configuration the client renders.</summary>
public sealed record FormTemplateResponse(
    Guid Id,
    string Key,
    string Title,
    string Description,
    int Version,
    string Status,
    JsonElement Schema,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ModifiedAt);

/// <summary>Creates a draft template. The key is a lowercase slug and is immutable afterwards.</summary>
public sealed record CreateFormTemplateRequest(
    [Required, MaxLength(100)] string Key,
    [Required, MaxLength(200)] string Title,
    [MaxLength(2000)] string? Description,
    JsonElement Schema);

/// <summary>Replaces the content of a draft template.</summary>
public sealed record UpdateFormTemplateRequest(
    [Required, MaxLength(200)] string Title,
    [MaxLength(2000)] string? Description,
    JsonElement Schema);

/// <summary>Answers keyed by field name. Validated against the published schema on the server.</summary>
public sealed record SubmitFormRequest([Required] Dictionary<string, JsonElement> Data);

/// <summary>A stored submission.</summary>
public sealed record FormSubmissionResponse(
    Guid Id,
    Guid TemplateId,
    string TemplateKey,
    int TemplateVersion,
    Guid SubmittedByUserId,
    string SubmittedByEmail,
    JsonElement Data,
    DateTimeOffset SubmittedAt);

/// <summary>The field types a template may use, so the client registry cannot drift from the server.</summary>
public sealed record FormFieldTypesResponse(IReadOnlyList<string> Types);

/// <summary>An uploaded proof file. Reference it from a proof answer by its id.</summary>
public sealed record FormUploadResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    Guid UploadedByUserId,
    string UploadedByEmail,
    DateTimeOffset UploadedAt);
