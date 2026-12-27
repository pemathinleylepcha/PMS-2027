using System.Text.Json;
using PMS.Application.Forms;
using PMS.Domain.Forms;

namespace PMS.Api.Models;

/// <summary>
/// A stored submission shown back to its owner. <see cref="Schema"/> is the template configuration the
/// answers were validated against, or <see langword="null"/> when the template can no longer be read.
/// <see cref="Answers"/> is the stored answer object flattened to display strings, keyed by field name.
/// </summary>
public sealed record FormSubmissionView(FormSubmissionDetail Submission, FormSchema? Schema)
{
    public IReadOnlyDictionary<string, string> Answers { get; init; } = ReadAnswers(Submission.DataJson);

    /// <summary>
    /// Flattens the stored answer object into display text. A malformed payload yields an empty map
    /// rather than throwing, so a damaged row still renders a page instead of a 500.
    /// </summary>
    private static Dictionary<string, string> ReadAnswers(string dataJson)
    {
        var answers = new Dictionary<string, string>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(dataJson))
        {
            return answers;
        }

        try
        {
            using var document = JsonDocument.Parse(dataJson);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return answers;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                answers[property.Name] = Display(property.Value);
            }
        }
        catch (JsonException)
        {
            return answers;
        }

        return answers;
    }

    private static string Display(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "Yes",
        JsonValueKind.False => "No",
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.Array => string.Join(", ", value.EnumerateArray().Select(Display)),
        JsonValueKind.Object => DisplayProof(value),
        _ => value.GetRawText()
    };

    /// <summary>
    /// A proof answer is an object with a kind and either a url or a file id. Showing the raw JSON would
    /// put braces in front of the user, so the meaningful member is surfaced instead.
    /// </summary>
    private static string DisplayProof(JsonElement value)
    {
        if (value.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
        {
            return url.GetString() ?? string.Empty;
        }

        if (value.TryGetProperty("fileId", out var fileId) && fileId.ValueKind == JsonValueKind.String)
        {
            return $"Uploaded file {fileId.GetString()}";
        }

        return value.GetRawText();
    }
}
