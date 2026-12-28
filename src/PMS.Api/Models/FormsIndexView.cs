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

    /// <summary>
    /// The progress a person sees on their own form, in the order the appraisal moves: the self
    /// appraisal, then the appraiser, then the faculty member's response, then the reviewer.
    /// </summary>
    public static string ProgressFor(AppraisalSummary? appraisal) => appraisal?.Status switch
    {
        null => "Self appraisal pending",
        "SubmittedToHod" => "Self appraisal completed | Appraiser pending",
        "HodAssessmentCompleted" => "Self appraisal completed | Appraiser completed | Awaiting your decision",
        "AcceptedByFaculty" => "Self appraisal completed | Appraiser completed | Satisfied",
        "RejectedByFaculty" => "Self appraisal completed | Appraiser completed | Not satisfied | Reviewer pending",
        "ForwardedToHr" => "Self appraisal completed | Appraiser completed | Not satisfied | Reviewer completed",
        _ => appraisal.Status,
    };
}
