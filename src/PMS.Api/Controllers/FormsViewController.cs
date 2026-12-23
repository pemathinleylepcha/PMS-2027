using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Api.Models;
using PMS.Application.Forms;
using PMS.Domain.Forms;

namespace PMS.Api.Controllers;

/// <summary>
/// Server-rendered skeleton for the form pages. Markup only: no styling, no client script, and no
/// submission handler yet. Only published templates are rendered, which is the same visibility rule
/// the API applies to a non-administrator, so the pages stay free of drafts and of any user data.
/// </summary>
[AllowAnonymous]
[Route("forms")]
public sealed class FormsViewController(IFormService forms) : Controller
{
    /// <summary>Lists published templates.</summary>
    [HttpGet("")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        var templates = await forms.ListTemplatesAsync(false, cancellationToken).ConfigureAwait(false);

        return View(templates);
    }

    /// <summary>Renders one published template as plain fields.</summary>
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

        var parsed = FormSchema.Parse(result.Value.SchemaJson);

        if (!parsed.IsValid || parsed.Schema is null)
        {
            return NotFound();
        }

        return View(new FormTemplateView(result.Value, parsed.Schema));
    }
}
