using PMS.Application.Forms;
using PMS.Domain.Forms;

namespace PMS.Api.Models;

/// <summary>
/// A published template together with its parsed schema, so a view can render sections and fields
/// without re-parsing JSON in markup. <see cref="Errors"/> and <see cref="Values"/> are filled only when
/// a submission was rejected and the page is re-rendered with what the user typed.
/// </summary>
public sealed record FormTemplateView(FormTemplateDetail Template, FormSchema Schema)
{
    public IReadOnlyDictionary<string, string[]> Errors { get; init; } =
        new Dictionary<string, string[]>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}
