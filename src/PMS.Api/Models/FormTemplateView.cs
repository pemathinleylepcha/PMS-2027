using PMS.Application.Forms;
using PMS.Domain.Forms;

namespace PMS.Api.Models;

/// <summary>
/// A published template together with its parsed schema, so a view can render sections and fields
/// without re-parsing JSON in markup.
/// </summary>
public sealed record FormTemplateView(FormTemplateDetail Template, FormSchema Schema);
