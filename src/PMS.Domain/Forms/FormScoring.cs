using System.Globalization;
using System.Text.Json;

namespace PMS.Domain.Forms;

/// <summary>
/// One section's contribution to the final score. <see cref="Weighted"/> is the section's earned marks
/// scaled by its weightage, so a section worth 25% contributes at most 25 to the total.
/// </summary>
public sealed record SectionScore(
    string SectionId,
    string Title,
    int Weightage,
    decimal Earned,
    decimal Max,
    decimal Weighted)
{
    /// <summary>Share of the section's own marks that were earned, 0 to 1. Zero when nothing is marked.</summary>
    public decimal Ratio => Max > 0m ? Earned / Max : 0m;
}

/// <summary>
/// A scored submission: every section's weighted contribution and the total out of 100.
/// </summary>
public sealed record FormScore(IReadOnlyList<SectionScore> Sections, decimal Total, decimal MaxTotal)
{
    /// <summary>Total as a percentage of the available marks, 0 to 100.</summary>
    public decimal Percentage => MaxTotal > 0m ? Total / MaxTotal * 100m : 0m;
}

/// <summary>
/// Turns stored answers into a score. The rule is fixed: a section's earned marks are divided by the
/// section's maximum and multiplied by the section's weightage, so a form whose weightages sum to 100
/// always totals out of 100 regardless of how many marks each section carries.
/// </summary>
public static class FormScoring
{
    /// <summary>
    /// Scores a submission against its schema. Answers that are missing, unmarked or not numeric
    /// contribute zero rather than throwing, so a partially filled form still scores.
    /// </summary>
    public static FormScore Score(FormSchema schema, IReadOnlyDictionary<string, JsonElement> answers)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(answers);

        var sections = new List<SectionScore>(schema.Sections.Count);

        foreach (var section in schema.Sections)
        {
            var earned = 0m;

            foreach (var field in section.Fields)
            {
                if (field.MaxMarks is null)
                {
                    continue;
                }

                if (answers.TryGetValue(field.Name, out var value)
                    && value.ValueKind == JsonValueKind.Number
                    && value.TryGetDecimal(out var score)
                    && score > 0m)
                {
                    earned += score > field.MaxMarks ? field.MaxMarks.Value : score;
                }
            }

            var max = section.TotalMarks;
            var weightage = section.Weightage ?? 0;
            var weighted = max > 0m ? earned / max * weightage : 0m;

            sections.Add(new SectionScore(section.Id, section.Title, weightage, earned, max, weighted));
        }

        var total = sections.Sum(item => item.Weighted);
        var maxTotal = sections.Sum(item => (decimal)item.Weightage);

        return new FormScore(sections, total, maxTotal);
    }

    /// <summary>Formats a score to two decimals with an invariant separator, for logs and reports.</summary>
    public static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
