using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Authentication;
using PMS.Api.Models;
using PMS.Application.Appraisals;
using PMS.Application.Forms;
using PMS.Application.Identity;
using PMS.Domain.Forms;
using PMS.Domain.Identity;

namespace PMS.Api.Controllers;

/// <summary>
/// Server-rendered form pages. The list and the field rendering are anonymous and show published
/// templates only, which is the same visibility rule the API applies to a non-administrator. Submitting
/// needs the browser cookie, because a navigation cannot carry a bearer token; the answers are still
/// validated by <see cref="IFormService"/> against the published schema, never by the page.
/// </summary>
[Route("forms")]
public sealed class FormsViewController(
    IFormService forms,
    IUserDirectory directory,
    IAppraisalService appraisals) : Controller
{
    /// <summary>
    /// Lists published templates. A signed-in person sees only the form assigned to them, because a
    /// person is assigned a form rather than choosing one.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        var templates = await forms.ListTemplatesAsync(false, cancellationToken).ConfigureAwait(false);

        var profile = await CurrentProfileAsync(cancellationToken).ConfigureAwait(false);

        if (profile is null || CanAuthorForms())
        {
            return View(new FormsIndexView(templates, []));
        }

        var assigned = templates
            .Where(template => IsAssigned(profile, template.Id, template.Key))
            .ToArray();

        var mine = await appraisals
            .ListAsync(profile.Id, null, cancellationToken)
            .ConfigureAwait(false);

        return View(new FormsIndexView(assigned, mine));
    }

    /// <summary>Renders one published template as plain fields.</summary>
    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await forms.GetTemplateAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null)
        {
            return NotFound();
        }

        if (result.Value.Status != nameof(FormTemplateStatus.Published))
        {
            return NotFound();
        }

        var profile = await CurrentProfileAsync(cancellationToken).ConfigureAwait(false);

        if (profile is not null && !CanAuthorForms() && !IsAssigned(profile, result.Value.Id, result.Value.Key))
        {
            return NotFound();
        }

        var parsed = FormSchema.Parse(result.Value.SchemaJson);

        if (!parsed.IsValid || parsed.Schema is null)
        {
            return NotFound();
        }

        return View(new FormTemplateView(result.Value, parsed.Schema));
    }

    /// <summary>
    /// Stores a submission posted by the signed-in browser. A rejected answer re-renders the form with
    /// the schema's per-field errors and what the user typed.
    /// </summary>
    [Authorize(AuthenticationSchemes = PmsCookieDefaults.Scheme)]
    [HttpPost("{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await forms.GetTemplateAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null
            || result.Value.Status != nameof(FormTemplateStatus.Published))
        {
            return NotFound();
        }

        var parsed = FormSchema.Parse(result.Value.SchemaJson);

        if (!parsed.IsValid || parsed.Schema is null)
        {
            return NotFound();
        }

        var userId = User.GetUserId();
        var email = User.GetEmail();

        if (userId is null || string.IsNullOrWhiteSpace(email))
        {
            return Challenge();
        }

        var profile = await CurrentProfileAsync(cancellationToken).ConfigureAwait(false);

        if (profile is not null && !CanAuthorForms())
        {
            if (AppraisalParticipation.IsPassive(profile.Roles))
            {
                return Forbid();
            }

            if (!IsAssigned(profile, result.Value.Id, result.Value.Key))
            {
                return NotFound();
            }
        }

        var form = await Request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
        var uploads = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var field in parsed.Schema.Fields)
        {
            if (field.Type != FormFieldType.Proof)
            {
                continue;
            }

            var file = form.Files.GetFile($"{field.Name}_file");

            if (file is null || file.Length == 0)
            {
                continue;
            }

            await using var content = file.OpenReadStream();

            var upload = await forms.UploadAsync(
                new UploadFormFileCommand(
                    content,
                    file.FileName,
                    file.ContentType,
                    file.Length,
                    userId.Value,
                    email),
                cancellationToken).ConfigureAwait(false);

            if (upload.Succeeded && upload.Value is not null)
            {
                uploads[field.Name] = upload.Value.Id;
            }
            else
            {
                errors[field.Name] = [upload.Message ?? "The file could not be uploaded."];
            }
        }

        var data = FormAnswerReader.Read(parsed.Schema, form, uploads);

        var submission = await forms.SubmitAsync(
            new SubmitFormCommand(id, data, userId.Value, email),
            cancellationToken).ConfigureAwait(false);

        if (submission.Succeeded && submission.Value is not null)
        {
            return Redirect($"/forms/submissions/{submission.Value.Id}");
        }

        foreach (var (field, messages) in submission.Errors ?? new Dictionary<string, string[]>(StringComparer.Ordinal))
        {
            errors[field] = messages;
        }

        return View(
            "Details",
            new FormTemplateView(result.Value, parsed.Schema)
            {
                Errors = errors,
                Values = ReadValues(form)
            });
    }

    /// <summary>Shows a stored submission back to the user who submitted it.</summary>
    [Authorize(AuthenticationSchemes = PmsCookieDefaults.Scheme)]
    [HttpGet("submissions/{id:guid}")]
    public async Task<IActionResult> SubmissionAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await forms.GetSubmissionAsync(id, cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || result.Value is null || result.Value.SubmittedByUserId != User.GetUserId())
        {
            return NotFound();
        }

        var template = await forms.GetTemplateAsync(result.Value.TemplateId, cancellationToken).ConfigureAwait(false);

        var schema = template.Value is null
            ? null
            : FormSchema.Parse(template.Value.SchemaJson).Schema;

        return View(new FormSubmissionView(result.Value, schema));
    }

    /// <summary>
    /// The text the browser posted, so a rejected form comes back filled in. Checkbox state and uploaded
    /// files are not echoed: a file input cannot be repopulated and the upload already happened.
    /// </summary>
    private static Dictionary<string, string> ReadValues(IFormCollection form)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in form)
        {
            var text = value.ToString();

            if (!string.IsNullOrEmpty(text))
            {
                values[key] = text;
            }
        }

        return values;
    }

    /// <summary>True when the caller authors forms, so the assignment rule does not apply to them.</summary>
    private bool CanAuthorForms() =>
        User.IsInRole(PmsRoles.Administrator) || User.IsInRole(PmsRoles.Hr);

    /// <summary>The caller's directory profile, or null when the cookie names nobody in the directory.</summary>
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
}
