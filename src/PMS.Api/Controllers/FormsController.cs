using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Contracts.Forms;
using PMS.Application.Forms;
using PMS.Domain.Forms;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Form templates and their submissions. Reading and submitting require an authenticated user;
/// creating, editing, publishing and archiving require the Administrator role. Every answer is
/// validated against the published schema here, whatever the client did.
/// </summary>
[ApiController]
[Route("api/forms")]
[Authorize]
[Tags("Forms")]
public sealed class FormsController(IFormService forms) : ControllerBase
{
    /// <summary>The field types a template may use.</summary>
    [HttpGet("field-types")]
    [ProducesResponseType<FormFieldTypesResponse>(StatusCodes.Status200OK)]
    public ActionResult<FormFieldTypesResponse> GetFieldTypes() =>
        Ok(new FormFieldTypesResponse(FormFieldTypes.All));

    /// <summary>
    /// Lists templates. Published templates are visible to everyone; drafts and archived versions only
    /// to an administrator.
    /// </summary>
    [HttpGet("templates")]
    [ProducesResponseType<IReadOnlyList<FormTemplateSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FormTemplateSummaryResponse>>> ListTemplatesAsync(
        CancellationToken cancellationToken)
    {
        var includeUnpublished = CanAuthorForms();
        var templates = await forms.ListTemplatesAsync(includeUnpublished, cancellationToken).ConfigureAwait(false);

        return Ok(templates.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one template with its configuration.</summary>
    [HttpGet("templates/{id:guid}")]
    [ProducesResponseType<FormTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormTemplateResponse>> GetTemplateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await forms.GetTemplateAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        if (result.Value.Status != nameof(FormTemplateStatus.Published) && !CanAuthorForms())
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>Creates a draft template. The schema is validated before anything is stored.</summary>
    [HttpPost("templates")]
    [Authorize(Roles = FormAuthorRoles)]
    [ProducesResponseType<FormTemplateResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FormTemplateResponse>> CreateTemplateAsync(
        CreateFormTemplateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Schema.ValueKind == JsonValueKind.Undefined)
        {
            return MissingSchema();
        }

        var result = await forms.CreateTemplateAsync(
            new CreateFormTemplateCommand(
                request.Key,
                request.Title,
                request.Description ?? string.Empty,
                request.Schema.GetRawText()),
            User.GetEmail(),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Created(
            new Uri($"/api/forms/templates/{result.Value.Id}", UriKind.Relative),
            ToResponse(result.Value));
    }

    /// <summary>Replaces the content of a draft template. Published templates are immutable.</summary>
    [HttpPut("templates/{id:guid}")]
    [Authorize(Roles = FormAuthorRoles)]
    [ProducesResponseType<FormTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FormTemplateResponse>> UpdateTemplateAsync(
        Guid id,
        UpdateFormTemplateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Schema.ValueKind == JsonValueKind.Undefined)
        {
            return MissingSchema();
        }

        var result = await forms.UpdateTemplateAsync(
            id,
            new UpdateFormTemplateCommand(
                request.Title,
                request.Description ?? string.Empty,
                request.Schema.GetRawText()),
            User.GetEmail(),
            cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Publishes a draft so it accepts submissions.</summary>
    [HttpPost("templates/{id:guid}/publish")]
    [Authorize(Roles = FormAuthorRoles)]
    [ProducesResponseType<FormTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FormTemplateResponse>> PublishTemplateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await forms.PublishTemplateAsync(id, User.GetEmail(), cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Archives a template so it stops accepting submissions.</summary>
    [HttpPost("templates/{id:guid}/archive")]
    [Authorize(Roles = FormAuthorRoles)]
    [ProducesResponseType<FormTemplateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FormTemplateResponse>> ArchiveTemplateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await forms.ArchiveTemplateAsync(id, User.GetEmail(), cancellationToken).ConfigureAwait(false);

        return result.Succeeded && result.Value is not null
            ? Ok(ToResponse(result.Value))
            : Failure(result);
    }

    /// <summary>Submits answers to a published template. The caller is taken from the token.</summary>
    [HttpPost("templates/{id:guid}/submissions")]
    [ProducesResponseType<FormSubmissionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FormSubmissionResponse>> SubmitAsync(
        Guid id,
        SubmitFormRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var userId = User.GetUserId();
        var email = User.GetEmail();

        if (userId is null || string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        var result = await forms.SubmitAsync(
            new SubmitFormCommand(id, request.Data, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Created(
            new Uri($"/api/forms/submissions/{result.Value.Id}", UriKind.Relative),
            ToResponse(result.Value));
    }

    /// <summary>Lists submissions: the caller's own, or every submission for an administrator.</summary>
    [HttpGet("submissions")]
    [ProducesResponseType<IReadOnlyList<FormSubmissionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FormSubmissionResponse>>> ListSubmissionsAsync(
        CancellationToken cancellationToken)
    {
        var isAdministrator = CanAuthorForms();
        var userId = User.GetUserId();

        if (!isAdministrator && userId is null)
        {
            return Unauthorized();
        }

        var submissions = await forms
            .ListSubmissionsAsync(isAdministrator ? null : userId, cancellationToken)
            .ConfigureAwait(false);

        return Ok(submissions.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one submission to its owner or to an administrator.</summary>
    [HttpGet("submissions/{id:guid}")]
    [ProducesResponseType<FormSubmissionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormSubmissionResponse>> GetSubmissionAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await forms.GetSubmissionAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        if (!CanAuthorForms() && result.Value.SubmittedByUserId != User.GetUserId())
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// Uploads a proof file and returns its id. The bytes are stored outside the web root and the id is
    /// bound to the caller, so only the uploader can attach it to a submission.
    /// </summary>
    [HttpPost("uploads")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<FormUploadResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FormUploadResponse>> UploadAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                title: "Upload is not accepted",
                detail: "The request must include a non-empty 'file' part.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "FORM_UPLOAD_INVALID"
                });
        }

        var userId = User.GetUserId();
        var email = User.GetEmail();

        if (userId is null || string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized();
        }

        await using var content = file.OpenReadStream();

        var result = await forms.UploadAsync(
            new UploadFormFileCommand(content, file.FileName, file.ContentType, file.Length, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        return Created(new Uri($"/api/forms/uploads/{result.Value.Id}", UriKind.Relative), ToResponse(result.Value));
    }

    /// <summary>Returns upload metadata to its owner or to an administrator.</summary>
    [HttpGet("uploads/{id:guid}")]
    [ProducesResponseType<FormUploadResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormUploadResponse>> GetUploadAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await forms.GetUploadAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        if (!CanAuthorForms() && result.Value.UploadedByUserId != User.GetUserId())
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>Streams an uploaded file to its owner or to an administrator.</summary>
    [HttpGet("uploads/{id:guid}/content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadUploadAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await forms.OpenUploadAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        if (!CanAuthorForms() && result.Value.Detail.UploadedByUserId != User.GetUserId())
        {
            await result.Value.Content.DisposeAsync().ConfigureAwait(false);

            return NotFound();
        }

        return File(
            result.Value.Content,
            result.Value.Detail.ContentType,
            result.Value.Detail.FileName,
            enableRangeProcessing: true);
    }

    private ObjectResult Failure<T>(FormResult<T> result)
        where T : class
    {
        var (status, code, title) = result.Failure switch
        {
            FormFailureReason.NotFound => (StatusCodes.Status404NotFound, "FORM_NOT_FOUND", "Form not found"),
            FormFailureReason.NotPublished => (StatusCodes.Status409Conflict, "FORM_NOT_PUBLISHED", "Form is not published"),
            FormFailureReason.Immutable => (StatusCodes.Status409Conflict, "FORM_IMMUTABLE", "Form cannot be changed"),
            FormFailureReason.Conflict => (StatusCodes.Status409Conflict, "FORM_EXISTS", "Form already exists"),
            FormFailureReason.InvalidKey => (StatusCodes.Status400BadRequest, "FORM_KEY_INVALID", "Form key is not valid"),
            FormFailureReason.InvalidSchema => (StatusCodes.Status400BadRequest, "FORM_SCHEMA_INVALID", "Form schema is not valid"),
            FormFailureReason.InvalidSubmission => (StatusCodes.Status400BadRequest, "VALIDATION_FAILED", "Request validation failed"),
            FormFailureReason.InvalidUpload => (StatusCodes.Status400BadRequest, "FORM_UPLOAD_INVALID", "Upload is not accepted"),
            _ => (StatusCodes.Status400BadRequest, "FORM_REQUEST_INVALID", "Form request is not valid")
        };

        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = code };

        if (result.Errors is { Count: > 0 })
        {
            extensions["errors"] = result.Errors;
        }

        return Problem(title: title, detail: result.Message, statusCode: status, extensions: extensions);
    }

    private ObjectResult MissingSchema() =>
        Problem(
            title: "Form schema is not valid",
            detail: "The request must include a 'schema' object.",
            statusCode: StatusCodes.Status400BadRequest,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["code"] = "FORM_SCHEMA_INVALID"
            });

    private static FormTemplateSummaryResponse ToResponse(FormTemplateSummary template) =>
        new(
            template.Id,
            template.Key,
            template.Title,
            template.Description,
            template.Version,
            template.Status,
            template.PublishedAt,
            template.FieldCount,
            template.CreatedAt);

    private static FormTemplateResponse ToResponse(FormTemplateDetail template) =>
        new(
            template.Id,
            template.Key,
            template.Title,
            template.Description,
            template.Version,
            template.Status,
            JsonSerializer.Deserialize<JsonElement>(template.SchemaJson),
            template.PublishedAt,
            template.ArchivedAt,
            template.CreatedAt,
            template.ModifiedAt);

    private static FormSubmissionResponse ToResponse(FormSubmissionDetail submission) =>        new(
            submission.Id,
            submission.TemplateId,
            submission.TemplateKey,
            submission.TemplateVersion,
            submission.SubmittedByUserId,
            submission.SubmittedByEmail,
            JsonSerializer.Deserialize<JsonElement>(submission.DataJson),
            submission.SubmittedAt);

    private static FormUploadResponse ToResponse(FormUploadDetail upload) =>
        new(
            upload.Id,
            upload.FileName,
            upload.ContentType,
            upload.SizeBytes,
            upload.UploadedByUserId,
            upload.UploadedByEmail,
            upload.UploadedAt);

    /// <summary>Roles that may author, publish and archive templates, and see every submission.</summary>
    private const string FormAuthorRoles = PmsRoles.Administrator + "," + PmsRoles.Hr;

    /// <summary>True when the caller may author forms and read submissions they do not own.</summary>
    private bool CanAuthorForms() =>
        User.IsInRole(PmsRoles.Administrator) || User.IsInRole(PmsRoles.Hr);
}
