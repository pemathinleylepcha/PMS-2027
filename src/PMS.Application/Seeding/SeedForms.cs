using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PMS.Application.Seeding;

/// <summary>
/// The master appraisal form and the nine institute form codes derived from it. The sections and
/// questions come from <see cref="QuestionBank"/>; only the section weightages differ per code, and a
/// code may drop a section entirely (a non-clinical role carries no service section). Each code's
/// weightages total 100.
/// </summary>
public static class SeedForms
{
    /// <summary>One section of the master form: its identity, title and the questions it asks.</summary>
    public sealed record MasterSection(string Id, string Title, IReadOnlyList<MasterQuestion> Questions);

    /// <summary>One question: a name, a label and the marks it can score.</summary>
    public sealed record MasterQuestion(string Name, string Label, decimal MaxMarks, bool AttachmentRequired);

    /// <summary>A form derived from the master by applying a weightage to each section it keeps.</summary>
    public sealed record FormVariant(string Key, string Title, string Description, IReadOnlyDictionary<string, int> Weightages);

    /// <summary>
    /// The sections every variant is built from, taken from <see cref="QuestionBank"/>. The marks each
    /// question carries are fixed by the bank, so the only thing a variant changes is how much each
    /// section is worth.
    /// </summary>
    public static IReadOnlyList<MasterSection> MasterSections { get; } =
    [
        .. QuestionBank.Load().Select(section => new MasterSection(
            section.Id,
            section.Title,
            [.. section.Questions.Select(question => new MasterQuestion(question.Name, question.Label, question.MaxMarks, question.AttachmentRequired))]))
    ];

    /// <summary>
    /// The institute's nine form codes. A section weighted zero is left out of the form rather than
    /// carried at zero, so a non-clinical role is never asked for service evidence.
    /// </summary>
    public static IReadOnlyList<FormVariant> Variants { get; } =
    [
        new("ncap001", "NCAP001 — Non Clinical assistant Prof & Prof without add",
            "Non-clinical assistant professor and professor without an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 25, ["research"] = 35, ["administration"] = 30, ["competencies"] = 10
            }),
        new("ncap002", "NCAP002 — Non Clinical assistant Prof & Prof with add",
            "Non-clinical assistant professor and professor holding an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 25, ["research"] = 45, ["administration"] = 20, ["competencies"] = 10
            }),
        new("ncap003", "NCAP003 — Non Clinical assistant faculty & visiting faculty without add",
            "Non-clinical assistant and visiting faculty without an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 35, ["research"] = 45, ["administration"] = 10, ["competencies"] = 10
            }),
        new("ncap004", "NCAP004 — Non Clinical assistant faculty & visiting faculty with add",
            "Non-clinical assistant and visiting faculty holding an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 20, ["research"] = 45, ["administration"] = 25, ["competencies"] = 10
            }),
        new("cap001", "CAP001 — Clinical assistant Prof & Prof without add",
            "Clinical assistant professor and professor without an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 20, ["service"] = 35, ["research"] = 15, ["administration"] = 20, ["competencies"] = 10
            }),
        new("cap002", "CAP002 — Clinical assistant Prof & Prof with add",
            "Clinical assistant professor and professor holding an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 20, ["service"] = 25, ["research"] = 15, ["administration"] = 30, ["competencies"] = 10
            }),
        new("cap003", "CAP003 — Clinical assistant faculty & visiting faculty without add",
            "Clinical assistant and visiting faculty without an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 30, ["service"] = 30, ["research"] = 20, ["administration"] = 10, ["competencies"] = 10
            }),
        new("cap004", "CAP004 — Clinical assistant faculty & visiting faculty with add",
            "Clinical assistant and visiting faculty holding an additional qualification.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 30, ["service"] = 25, ["research"] = 20, ["administration"] = 15, ["competencies"] = 10
            }),
        new("cap005", "CAP005 — Librarian & Warden",
            "Librarian and warden, appraised on academic and research work without clinical service.",
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["academic"] = 40, ["research"] = 40, ["administration"] = 10, ["competencies"] = 10
            })
    ];

    /// <summary>
    /// Builds the schema JSON for one variant: the master's sections, filtered to those the variant
    /// weights, each carrying its weightage and its questions with their marks.
    /// </summary>
    public static string BuildSchema(FormVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);

        var builder = new StringBuilder();
        builder.Append("{\"sections\":[");

        var written = 0;

        foreach (var section in MasterSections)
        {
            if (!variant.Weightages.TryGetValue(section.Id, out var weightage))
            {
                continue;
            }

            if (written++ > 0)
            {
                builder.Append(',');
            }

            builder.Append(CultureInfo.InvariantCulture, $"{{");
            builder.Append(CultureInfo.InvariantCulture, $"\"id\":{JsonSerializer.Serialize(section.Id)},");
            builder.Append(CultureInfo.InvariantCulture, $"\"title\":{JsonSerializer.Serialize(section.Title)},");
            builder.Append(CultureInfo.InvariantCulture, $"\"weightage\":{weightage},");
            builder.Append("\"fields\":[");

            var fieldIndex = 0;

            foreach (var question in section.Questions)
            {
                if (fieldIndex++ > 0)
                {
                    builder.Append(',');
                }

                builder.Append(CultureInfo.InvariantCulture, $"{{");
                builder.Append(CultureInfo.InvariantCulture, $"\"name\":{JsonSerializer.Serialize(question.Name)},");
                builder.Append("\"type\":\"number\",");
                builder.Append(CultureInfo.InvariantCulture, $"\"label\":{JsonSerializer.Serialize(question.Label)},");
                builder.Append("\"required\":false,");
                builder.Append(CultureInfo.InvariantCulture, $"\"maxMarks\":{question.MaxMarks}");
                builder.Append('}');

                // Each question carries its own comment box, and its own proof slot when the bank asks
                // for an attachment, so the page can render one card per question.
                builder.Append(',');
                builder.Append(CultureInfo.InvariantCulture, $"{{");
                builder.Append(CultureInfo.InvariantCulture, $"\"name\":{JsonSerializer.Serialize(question.Name + "Comments")},");
                builder.Append("\"type\":\"textarea\",");
                builder.Append("\"label\":\"Comments\",");
                builder.Append("\"maxLength\":500");
                builder.Append('}');

                if (question.AttachmentRequired)
                {
                    builder.Append(',');
                    builder.Append(CultureInfo.InvariantCulture, $"{{");
                    builder.Append(CultureInfo.InvariantCulture, $"\"name\":{JsonSerializer.Serialize(question.Name + "Proof")},");
                    builder.Append("\"type\":\"proof\",");
                    builder.Append("\"label\":\"Attachment / Link\",");
                    builder.Append("\"proofModes\":[\"upload\",\"link\"]");
                    builder.Append('}');
                }
            }

            builder.Append("]}");
        }

        builder.Append("]}");

        return builder.ToString();
    }

    /// <summary>Every variant paired with its schema JSON, ready to seed.</summary>
    public static IReadOnlyList<(FormVariant Variant, string SchemaJson)> All { get; } =
        [.. Variants.Select(variant => (variant, BuildSchema(variant)))];
}
