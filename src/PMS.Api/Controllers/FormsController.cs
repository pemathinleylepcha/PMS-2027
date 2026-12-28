using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Contracts.Forms;
using PMS.Application.Appraisals;
using PMS.Application.Forms;
using PMS.Application.Identity;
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
public sealed class FormsController(
    IFormService forms,
    IUserDirectory directory,
    IAppraisalService appraisals) : ControllerBase
{
    /// <summary>The field types a template may use.</summary>
    [HttpGet("field-types")]
    [ProducesResponseType<FormFieldTypesResponse>(StatusCodes.Status200OK)]
    public ActionResult<FormFieldTypesResponse> GetFieldTypes() =>
        Ok(new FormFieldTypesResponse(FormFieldTypes.All));

    /// <summary>
    /// Lists templates. An author sees every version; everyone else sees only the one form assigned to
    /// them, because a person is assigned a form rather than choosing one. Drafts and archived versions
    /// stay hidden from non-authors.
    /// </summary>
    [HttpGet("templates")]
    [ProducesResponseType<IReadOnlyList<FormTemplateSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FormTemplateSummaryResponse>>> ListTemplatesAsync(
        CancellationToken cancellationToken)
    {
        var includeUnpublished = CanAuthorForms();
        var templates = await forms.ListTemplatesAsync(includeUnpublished, cancellationToken).ConfigureAwait(false);

        if (includeUnpublished)
        {
            return Ok(templates.Select(ToResponse).ToArray());
        }

        var profile = await CurrentProfileAsync(cancellationToken).ConfigureAwait(false);

        if (profile is null)
        {
            return Ok(Array.Empty<FormTemplateSummaryResponse>());
        }

        var assigned = templates
            .Where(template => IsAssigned(profile, template.Id, template.Key))
            .ToArray();

        return Ok(assigned.Select(ToResponse).ToArray());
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

        var refusal = await RefuseUnassignedSubmissionAsync(id, userId.Value, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
        {
            return refusal;
        }

        var result = await forms.SubmitAsync(
            new SubmitFormCommand(id, request.Data, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return Failure(result);
        }

        // A stored self-appraisal must reach the appraiser even when it was submitted from the plain
        // form page, so the appraisal record is created here rather than only through /api/appraisals.
        await appraisals
            .EnsureForSubmissionAsync(result.Value.Id, userId.Value, email, cancellationToken)
            .ConfigureAwait(false);

        return Created(
            new Uri($"/api/forms/submissions/{result.Value.Id}", UriKind.Relative),
            ToResponse(result.Value));
    }

    /// <summary>
    /// Lists submissions: the caller's own plus everyone below them in the reporting tree, or every
    /// submission for an oversight role. An appraiser therefore sees the self-appraisals of the people
    /// they appraise.
    /// </summary>
    [HttpGet("submissions")]
    [ProducesResponseType<IReadOnlyList<FormSubmissionResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FormSubmissionResponse>>> ListSubmissionsAsync(
        CancellationToken cancellationToken)
    {
        var isOversight = CanOverseeAll();
        var userId = User.GetUserId();

        if (!isOversight && userId is null)
        {
            return Unauthorized();
        }

        IReadOnlyCollection<Guid>? scope = null;

        if (!isOversight && userId is { } callerId)
        {
            var team = await directory.SubtreeAsync(callerId, cancellationToken).ConfigureAwait(false);
            var profile = await directory.GetAsync(callerId, cancellationToken).ConfigureAwait(false);

            var scopeIds = new List<Guid> { callerId };
            scopeIds.AddRange(team.Select(member => member.Id));

            if (profile.Succeeded && profile.Value?.AppraiserUserId is { } appraiserId)
            {
                scopeIds.Add(appraiserId);
            }

            scope = scopeIds;
        }

        var submissions = await forms
            .ListSubmissionsAsync(scope, cancellationToken)
            .ConfigureAwait(false);

        return Ok(submissions.Select(ToResponse).ToArray());
    }

    /// <summary>Returns one submission to its owner, to an appraiser above them, or to an oversight role.</summary>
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

        if (!CanAuthorForms() && !await CanReadSubmissionAsync(result.Value.SubmittedByUserId, cancellationToken)
                .ConfigureAwait(false))
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>
    /// True when the caller submitted the answer themselves or sits above the submitter in the reporting
    /// tree, which is what lets an appraiser open the self-appraisal they have to score.
    /// </summary>
    private async Task<bool> CanReadSubmissionAsync(Guid submittedByUserId, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } callerId)
        {
            return false;
        }

        if (callerId == submittedByUserId)
        {
            return true;
        }

        var team = await directory.SubtreeAsync(callerId, cancellationToken).ConfigureAwait(false);

        return team.Any(member => member.Id == submittedByUserId);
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

    /// <summary>Returns upload metadata to its owner, an author, or anyone above the owner in the tree.</summary>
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

        if (!CanAuthorForms()
            && !await CanReadSubmissionAsync(result.Value.UploadedByUserId, cancellationToken).ConfigureAwait(false))
        {
            return NotFound();
        }

        return Ok(ToResponse(result.Value));
    }

    /// <summary>Streams an uploaded file to its owner, an author, or anyone above the owner in the tree.</summary>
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

        if (!CanAuthorForms()
            && !await CanReadSubmissionAsync(result.Value.Detail.UploadedByUserId, cancellationToken).ConfigureAwait(false))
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

    /// <summary>
    /// True for the roles that see every submission rather than their own reporting subtree: the authors,
    /// plus the reviewer and the executive oversight the appraisal cycle reports up to.
    /// </summary>
    private bool CanOverseeAll() =>
        CanAuthorForms()
        || User.IsInRole(PmsRoles.Dean)
        || User.IsInRole(PmsRoles.ViceChancellor)
        || User.IsInRole(PmsRoles.Reviewer);

    /// <summary>The caller's directory profile, or null when the token names nobody in the directory.</summary>
    private async Task<UserProfile?> CurrentProfileAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return null;
        }

        var result = await directory.GetAsync(userId.Value, cancellationToken).ConfigureAwait(false);

        return result.Succeeded ? result.Value : null;
    }

    /// <summary>
    /// True when <paramref name="templateId"/> is the form assigned to <paramref name="profile"/>. The id
    /// is authoritative; the key is the fallback for a profile assigned before ids were recorded.
    /// </summary>
    private static bool IsAssigned(UserProfile profile, Guid templateId, string templateKey) =>
        profile.AssignedFormTemplateId is { } assigned
            ? assigned == templateId
            : !string.IsNullOrWhiteSpace(profile.AssignedFormKey)
                && string.Equals(profile.AssignedFormKey, templateKey, StringComparison.Ordinal);

    /// <summary>
    /// Refuses a submission the caller is not entitled to make: a passive participant never fills a form,
    /// and nobody may submit a form other than the one assigned to them. Returns null when allowed.
    /// </summary>
    private async Task<ObjectResult?> RefuseUnassignedSubmissionAsync(
        Guid templateId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (CanAuthorForms())
        {
            return null;
        }

        var profileResult = await directory.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        if (!profileResult.Succeeded || profileResult.Value is null)
        {
            return null;
        }

        var profile = profileResult.Value;

        if (AppraisalParticipation.IsPassive(profile.Roles))
        {
            return Problem(
                title: "Form not open to this role",
                detail: "This role reviews or administers appraisals and does not fill a form.",
                statusCode: StatusCodes.Status403Forbidden,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "FORM_ROLE_PASSIVE"
                });
        }

        if (profile.AssignedFormTemplateId is null && string.IsNullOrWhiteSpace(profile.AssignedFormKey))
        {
            return Problem(
                title: "No form assigned",
                detail: "No appraisal form is assigned to you yet. An administrator assigns one.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["code"] = "FORM_NOT_ASSIGNED"
                });
        }

        var templateResult = await forms.GetTemplateAsync(templateId, cancellationToken).ConfigureAwait(false);

        if (!templateResult.Succeeded || templateResult.Value is null)
        {
            return null;
        }

        // A draft or archived template is refused by the service with its own code, so the assignment
        // rule does not mask that answer.
        if (templateResult.Value.Status != nameof(FormTemplateStatus.Published))
        {
            return null;
        }

        if (IsAssigned(profile, templateResult.Value.Id, templateResult.Value.Key))
        {
            return null;
        }

        return Problem(
            title: "Form not assigned to you",
            detail: "You may only submit the appraisal form assigned to you.",
            statusCode: StatusCodes.Status403Forbidden,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["code"] = "FORM_NOT_ASSIGNED_TO_YOU"
            });
    }
}
