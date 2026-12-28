using PMS.Application.Appraisals;
using PMS.Application.Forms;

namespace PMS.Api.Models;

/// <summary>
/// The forms list. A signed-in person is assigned one form, so the page shows that form with the marks
/// already recorded against it rather than a catalogue to choose from.
/// </summary>
public sealed record FormsIndexView(
    IReadOnlyList<FormTemplateSummary> Templates,
    IReadOnlyList<AppraisalSummary> Appraisals)
{
    /// <summary>The appraisal recorded against a template, or null when it has not been started.</summary>
    public AppraisalSummary? For(string templateKey) =>
        Appraisals.FirstOrDefault(item => string.Equals(item.TemplateKey, templateKey, StringComparison.Ordinal));
}
