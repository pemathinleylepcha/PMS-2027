namespace PMS.Application.Forms;

/// <summary>Use cases for form templates and their submissions.</summary>
public interface IFormService
{
    Task<IReadOnlyList<FormTemplateSummary>> ListTemplatesAsync(bool includeUnpublished, CancellationToken cancellationToken);

    Task<FormResult<FormTemplateDetail>> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken);

    Task<FormResult<FormTemplateDetail>> CreateTemplateAsync(
        CreateFormTemplateCommand command,
        string? actor,
        CancellationToken cancellationToken);

    Task<FormResult<FormTemplateDetail>> UpdateTemplateAsync(
        Guid templateId,
        UpdateFormTemplateCommand command,
        string? actor,
        CancellationToken cancellationToken);

    Task<FormResult<FormTemplateDetail>> PublishTemplateAsync(Guid templateId, string? actor, CancellationToken cancellationToken);

    Task<FormResult<FormTemplateDetail>> ArchiveTemplateAsync(Guid templateId, string? actor, CancellationToken cancellationToken);

    Task<FormResult<FormSubmissionDetail>> SubmitAsync(SubmitFormCommand command, CancellationToken cancellationToken);

    Task<IReadOnlyList<FormSubmissionDetail>> ListSubmissionsAsync(
        IReadOnlyCollection<Guid>? submittedByUserIds,
        CancellationToken cancellationToken);

    Task<FormResult<FormSubmissionDetail>> GetSubmissionAsync(Guid submissionId, CancellationToken cancellationToken);

    Task<FormResult<FormUploadDetail>> UploadAsync(UploadFormFileCommand command, CancellationToken cancellationToken);

    Task<FormResult<FormUploadDetail>> GetUploadAsync(Guid uploadId, CancellationToken cancellationToken);

    /// <summary>Opens an uploaded file for reading, for its owner or an administrator.</summary>
    Task<FormResult<FormUploadContent>> OpenUploadAsync(Guid uploadId, CancellationToken cancellationToken);
}

/// <summary>An uploaded file's bytes together with the metadata needed to serve them.</summary>
public sealed record FormUploadContent(FormUploadDetail Detail, Stream Content);
