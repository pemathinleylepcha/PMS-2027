using PMS.Application.Common.Abstractions;
using PMS.Application.Forms.Abstractions;
using PMS.Domain.Forms;

namespace PMS.Application.Forms;

/// <inheritdoc />
public sealed class FormService(
    IFormTemplateStore templates,
    IFormSubmissionStore submissions,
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

        var errors = parsed.Schema.ValidateSubmission(command.Data);

        if (errors.Count > 0)
        {
            return new FormResult<FormSubmissionDetail>(
                FormFailureReason.InvalidSubmission,
                "One or more answers are not valid for this form.",
                errors);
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
        Guid? submittedByUserId,
        CancellationToken cancellationToken)
    {
        var all = await submissions.ListAsync(submittedByUserId, cancellationToken).ConfigureAwait(false);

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
