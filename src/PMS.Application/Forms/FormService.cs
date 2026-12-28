using Microsoft.Extensions.Options;
using PMS.Application.Common.Abstractions;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;

namespace PMS.Application.Forms;

/// <inheritdoc />
public sealed class FormService(
    IFormTemplateStore templates,
    IFormSubmissionStore submissions,
    IFormUploadStore uploads,
    IFormFileStorage files,
    IOptions<FormStoreOptions> options,
    IClock clock) : IFormService
{
    public async Task<IReadOnlyList<FormTemplateSummary>> ListTemplatesAsync(
        bool includeUnpublished,
        CancellationToken cancellationToken)
    {
        var all = await templates.ListAsync(includeUnpublished, cancellationToken).ConfigureAwait(false);

        return all.Select(ToSummary).ToArray();
    }

    public async Task<FormResult<FormTemplateDetail>> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken)
    {
        var template = await templates.FindByIdAsync(templateId, cancellationToken).ConfigureAwait(false);

        return template is null
            ? NotFound()
            : new FormResult<FormTemplateDetail>(ToDetail(template));
    }

    public async Task<FormResult<FormTemplateDetail>> CreateTemplateAsync(
        CreateFormTemplateCommand command,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var key = command.Key.Trim();

        if (!IsValidKey(key))
        {
            return new FormResult<FormTemplateDetail>(
                FormFailureReason.InvalidKey,
                "The key must be lowercase letters, digits and hyphens, start with a letter and be at most 100 characters.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["key"] = ["Use a slug such as 'employee-review'."]
                });
        }

        if (await templates.ExistsAsync(key, 1, cancellationToken).ConfigureAwait(false))
        {
            return new FormResult<FormTemplateDetail>(
                FormFailureReason.Conflict,
                $"A template with the key '{key}' already exists.");
        }

        var parsed = FormSchema.Parse(command.SchemaJson);

        if (!parsed.IsValid)
        {
            return InvalidSchema(parsed.Errors);
        }

        var now = clock.UtcNow;
        var template = new FormTemplate
        {
            Key = key,
            Title = command.Title.Trim(),
            Description = command.Description.Trim(),
            Version = 1,
            Status = FormTemplateStatus.Draft,
            SchemaJson = command.SchemaJson,
            CreatedAt = now,
            CreatedBy = actor
        };

        await templates.AddAsync(template, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormTemplateDetail>(ToDetail(template));
    }

    public async Task<FormResult<FormTemplateDetail>> UpdateTemplateAsync(
        Guid templateId,
        UpdateFormTemplateCommand command,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var template = await templates.FindByIdAsync(templateId, cancellationToken).ConfigureAwait(false);

        if (template is null)
        {
            return NotFound();
        }

        if (!template.IsEditable)
        {
            return Immutable(template);
        }

        var parsed = FormSchema.Parse(command.SchemaJson);

        if (!parsed.IsValid)
        {
            return InvalidSchema(parsed.Errors);
        }

        template.UpdateDraft(command.Title.Trim(), command.Description.Trim(), command.SchemaJson, clock.UtcNow, actor);

        await templates.UpdateAsync(template, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormTemplateDetail>(ToDetail(template));
    }

    public async Task<FormResult<FormTemplateDetail>> PublishTemplateAsync(
        Guid templateId,
        string? actor,
        CancellationToken cancellationToken)
    {
        var template = await templates.FindByIdAsync(templateId, cancellationToken).ConfigureAwait(false);

        if (template is null)
        {
            return NotFound();
        }

        if (!template.IsEditable)
        {
            return Immutable(template);
        }

        var parsed = FormSchema.Parse(template.SchemaJson);

        if (!parsed.IsValid)
        {
            return InvalidSchema(parsed.Errors);
        }

        template.Publish(clock.UtcNow, actor);

        await templates.UpdateAsync(template, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormTemplateDetail>(ToDetail(template));
    }

    public async Task<FormResult<FormTemplateDetail>> ArchiveTemplateAsync(
        Guid templateId,
        string? actor,
        CancellationToken cancellationToken)
    {
        var template = await templates.FindByIdAsync(templateId, cancellationToken).ConfigureAwait(false);

        if (template is null)
        {
            return NotFound();
        }

        if (template.Status == FormTemplateStatus.Archived)
        {
            return Immutable(template);
        }

        template.Archive(clock.UtcNow, actor);

        await templates.UpdateAsync(template, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormTemplateDetail>(ToDetail(template));
    }

    public async Task<FormResult<FormSubmissionDetail>> SubmitAsync(
        SubmitFormCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var template = await templates.FindByIdAsync(command.TemplateId, cancellationToken).ConfigureAwait(false);

        if (template is null)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.NotFound,
                "No form template with that id exists.");
        }

        if (template.Status != FormTemplateStatus.Published)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.NotPublished,
                $"The template '{template.Key}' is {template.Status} and does not accept submissions.");
        }

        var parsed = FormSchema.Parse(template.SchemaJson);

        if (!parsed.IsValid || parsed.Schema is null)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.InvalidSchema,
                "The published template configuration is not valid.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["schema"] = [.. parsed.Errors]
                });
        }

        var errors = parsed.Schema.ValidateSubmission(command.Data, command.RequireProof);

        if (errors.Count > 0)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.InvalidSubmission,
                "One or more answers are not valid for this form.",
                errors);
        }

        if (await CheckUploadOwnershipAsync(parsed.Schema, command, cancellationToken).ConfigureAwait(false) is { } uploadErrors)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.InvalidSubmission,
                "One or more answers are not valid for this form.",
                uploadErrors);
        }

        var submission = new FormSubmission
        {
            TemplateId = template.Id,
            TemplateKey = template.Key,
            TemplateVersion = template.Version,
            SubmittedByUserId = command.SubmittedByUserId,
            SubmittedByEmail = command.SubmittedByEmail,
            DataJson = SerializeAnswers(command.Data),
            SubmittedAt = clock.UtcNow
        };

        await submissions.AddAsync(submission, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormSubmissionDetail>(ToDetail(submission));
    }

    public async Task<IReadOnlyList<FormSubmissionDetail>> ListSubmissionsAsync(
        IReadOnlyCollection<Guid>? submittedByUserIds,
        CancellationToken cancellationToken)
    {
        var all = await submissions.ListAsync(submittedByUserIds, cancellationToken).ConfigureAwait(false);

        return all.Select(ToDetail).ToArray();
    }

    public async Task<FormResult<FormSubmissionDetail>> GetSubmissionAsync(
        Guid submissionId,
        CancellationToken cancellationToken)
    {
        var submission = await submissions.FindByIdAsync(submissionId, cancellationToken).ConfigureAwait(false);

        return submission is null
            ? new FormResult<FormSubmissionDetail>(FormFailureReason.NotFound, "No submission with that id exists.")
            : new FormResult<FormSubmissionDetail>(ToDetail(submission));
    }

    public async Task<FormResult<FormUploadDetail>> UploadAsync(
        UploadFormFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settings = options.Value;
        var contentType = command.ContentType?.Trim() ?? string.Empty;

        if (command.Length <= 0)
        {
            return InvalidUpload("The uploaded file is empty.");
        }

        if (command.Length > settings.MaxUploadBytes)
        {
            return InvalidUpload($"The uploaded file is larger than {settings.MaxUploadBytes} bytes.");
        }

        if (!settings.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            return InvalidUpload(
                $"The content type '{contentType}' is not accepted. Allowed: {string.Join(", ", settings.AllowedContentTypes)}.");
        }

        var fileName = Path.GetFileName(command.FileName?.Trim() ?? string.Empty);

        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > FormProof.MaxFileNameLength)
        {
            return InvalidUpload($"A file name of 1 to {FormProof.MaxFileNameLength} characters is required.");
        }

        var upload = new FormUpload
        {
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = command.Length,
            StoredName = $"{Guid.CreateVersion7():N}{ExtensionFor(contentType)}",
            UploadedByUserId = command.UploadedByUserId,
            UploadedByEmail = command.UploadedByEmail,
            UploadedAt = clock.UtcNow
        };

        await files.SaveAsync(command.Content, upload.StoredName, cancellationToken).ConfigureAwait(false);
        await uploads.AddAsync(upload, cancellationToken).ConfigureAwait(false);

        return new FormResult<FormUploadDetail>(ToDetail(upload));
    }

    public async Task<FormResult<FormUploadDetail>> GetUploadAsync(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await uploads.FindByIdAsync(uploadId, cancellationToken).ConfigureAwait(false);

        return upload is null
            ? new FormResult<FormUploadDetail>(FormFailureReason.NotFound, "No upload with that id exists.")
            : new FormResult<FormUploadDetail>(ToDetail(upload));
    }

    public async Task<FormResult<FormUploadContent>> OpenUploadAsync(Guid uploadId, CancellationToken cancellationToken)
    {
        var upload = await uploads.FindByIdAsync(uploadId, cancellationToken).ConfigureAwait(false);

        if (upload is null)
        {
            return new FormResult<FormUploadContent>(FormFailureReason.NotFound, "No upload with that id exists.");
        }

        var content = await files.OpenReadAsync(upload.StoredName, cancellationToken).ConfigureAwait(false);

        return content is null
            ? new FormResult<FormUploadContent>(FormFailureReason.NotFound, "The uploaded file is no longer stored.")
            : new FormResult<FormUploadContent>(new FormUploadContent(ToDetail(upload), content));
    }

    /// <summary>
    /// A proof answer may only reference an upload the submitter owns. Without this check a client could
    /// cite another user's file id and attach it to its own submission.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, string[]>?> CheckUploadOwnershipAsync(
        FormSchema schema,
        SubmitFormCommand command,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string[]>? errors = null;

        foreach (var field in schema.Fields)
        {
            if (field.Type != FormFieldType.Proof
                || !command.Data.TryGetValue(field.Name, out var value)
                || !FormProof.TryRead(value, out var proof, out _)
                || !proof.IsUpload
                || proof.FileId is not { } fileId)
            {
                continue;
            }

            var upload = await uploads.FindByIdAsync(fileId, cancellationToken).ConfigureAwait(false);

            if (upload is not null && upload.UploadedByUserId == command.SubmittedByUserId)
            {
                continue;
            }

            errors ??= new Dictionary<string, string[]>(StringComparer.Ordinal);
            errors[field.Name] = ["The uploaded file is not available to this user."];
        }

        return errors;
    }

    private static FormResult<FormUploadDetail> InvalidUpload(string message) =>
        new(
            FormFailureReason.InvalidUpload,
            message,
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["file"] = [message] });

    private static string ExtensionFor(string contentType) =>
        contentType.ToLowerInvariant() switch
        {
            "application/pdf" => ".pdf",
            "application/msword" => ".doc",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => ".docx",
            "application/vnd.oasis.opendocument.text" => ".odt",
            "application/rtf" => ".rtf",
            "text/plain" => ".txt",
            "application/vnd.ms-excel" => ".xls",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" => ".xlsx",
            "application/vnd.oasis.opendocument.spreadsheet" => ".ods",
            "text/csv" => ".csv",
            "application/vnd.ms-powerpoint" => ".ppt",
            "application/vnd.openxmlformats-officedocument.presentationml.presentation" => ".pptx",
            "application/vnd.oasis.opendocument.presentation" => ".odp",
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/gif" => ".gif",
            "image/webp" => ".webp",
            "image/bmp" => ".bmp",
            "image/tiff" => ".tiff",
            "image/svg+xml" => ".svg",
            _ => ".bin"
        };

    private static FormUploadDetail ToDetail(FormUpload upload) =>
        new(
            upload.Id,
            upload.FileName,
            upload.ContentType,
            upload.SizeBytes,
            upload.UploadedByUserId,
            upload.UploadedByEmail,
            upload.UploadedAt);

    private static string SerializeAnswers(IReadOnlyDictionary<string, System.Text.Json.JsonElement> data) =>
        System.Text.Json.JsonSerializer.Serialize(
            data.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));

    private static bool IsValidKey(string key)
    {
        if (key.Length is 0 or > 100 || !char.IsAsciiLetterLower(key[0]))
        {
            return false;
        }

        foreach (var character in key)
        {
            if (!char.IsAsciiLetterLower(character) && !char.IsAsciiDigit(character) && character != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static FormResult<FormTemplateDetail> NotFound() =>
        new(FormFailureReason.NotFound, "No form template with that id exists.");

    private static FormResult<FormTemplateDetail> Immutable(FormTemplate template) =>
        new(
            FormFailureReason.Immutable,
            $"The template '{template.Key}' is {template.Status} and can no longer be changed.");

    private static FormResult<FormTemplateDetail> InvalidSchema(IReadOnlyList<string> errors) =>
        new(
            FormFailureReason.InvalidSchema,
            "The form schema is not valid.",
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["schema"] = [.. errors] });

    private static FormTemplateSummary ToSummary(FormTemplate template)
    {
        var parsed = FormSchema.Parse(template.SchemaJson);

        return new FormTemplateSummary(
            template.Id,
            template.Key,
            template.Title,
            template.Description,
            template.Version,
            template.Status.ToString(),
            template.PublishedAt,
            parsed.Schema?.Fields.Count ?? 0,
            template.CreatedAt);
    }

    private static FormTemplateDetail ToDetail(FormTemplate template) =>
        new(
            template.Id,
            template.Key,
            template.Title,
            template.Description,
            template.Version,
            template.Status.ToString(),
            template.SchemaJson,
            template.PublishedAt,
            template.ArchivedAt,
            template.CreatedAt,
            template.ModifiedAt);

    private static FormSubmissionDetail ToDetail(FormSubmission submission) =>
        new(
            submission.Id,
            submission.TemplateId,
            submission.TemplateKey,
            submission.TemplateVersion,
            submission.SubmittedByUserId,
            submission.SubmittedByEmail,
            submission.DataJson,
            submission.SubmittedAt);
}
