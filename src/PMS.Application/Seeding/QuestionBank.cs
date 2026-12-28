using System.Globalization;
using System.Text.Json;

namespace PMS.Application.Seeding;

/// <summary>
/// The question bank every appraisal form is built from: five sections, each carrying its questions
/// and the marks they score. The bank is read from <c>Docs/pms_sections.json</c>, which is untracked
/// on purpose, so the same sections are also compiled in as <see cref="BuiltIn"/> and used whenever
/// the file is absent or unreadable.
/// </summary>
public static class QuestionBank
{
    /// <summary>Where the bank lives, relative to the repository root.</summary>
    public const string DefaultPath = "Docs/pms_sections.json";

    /// <summary>One bank question. <see cref="Name"/> is generated from the section and the position.</summary>
    public sealed record BankQuestion(string Name, string Label, decimal MaxMarks, bool AttachmentRequired);

    /// <summary>One bank section and the questions it asks.</summary>
    public sealed record BankSection(string Id, string Title, IReadOnlyList<BankQuestion> Questions);

    /// <summary>
    /// The bank as compiled in, used when <see cref="DefaultPath"/> is missing. It mirrors the file
    /// question for question, so a clone without the untracked file still seeds the same forms.
    /// </summary>
    public static IReadOnlyList<BankSection> BuiltIn { get; } =
    [
        new("academic", "Academic",
        [
            new("academic_q1", "Punctual, knowledgeable, comes well prepared, has command over subject, communicates well, allows good interaction, creates good learning atmosphere, approachable,treats students well", 10, true),
            new("academic_q2", "Teaching hours (UG - Theory, SGT, SDL, Clinics and PG Classes) <50 hours in a year - 5 Points 51-100 hours in a year - 10 Points >100 hours in a year - 15 Points", 15, true),
            new("academic_q3", "Involvement in Evalutaion work (PCT, Sessional) 100% and submitted in time - 15 points 50-100% and sumbitted in time - 10 points <50% and/or NOT submitted in time - 5 points", 15, true),
            new("academic_q4", "Dept Exam Invigilation / Expert Asst Duty - 2 points per session", 10, true),
            new("academic_q5", "Uni Exam Invigilation / Expert Asst Duty - 2.5 points per session", 10, true),
            new("academic_q6", "Has Additional Qualification PhD, DM/MCH", 10, true),
            new("academic_q7", "Additional Certificate Course (Min duration 2 weeks) in 2026-27 - 5 points / Course", 10, true),
            new("academic_q8", "Invited, Speaker/Chairperson/Moderator at Conference/CME/Workshop, External Examiner, Trainer of SFCDC etc - 2 per invite or assignment", 10, true),
            new("academic_q9", "BOS/NMC/NAAC/NIRF Other Regulatory coordination work - 2 points / work done", 10, true)
        ]),
        new("service", "Service",
        [
            new("service_q1", "Punctual & Available in the hospital for patient care 9AM - 5PM and 24 hrs when on call", 5, true),
            new("service_q2", "IP occupancy (in case of Anesthesia and Radiology number of cases) as a Unit/Dept (Mar 2025 - Feb 2026) >80% of NMC requirement - 40 points 50-79% - 20 points <50% - 10 points", 40, true),
            new("service_q3", "Clinical Fellowship / Clinical Certificate courses / Additional Clinical Training courses of Minimum 2 weeks duration in 2026-27 - 5 per Course", 20, true),
            new("service_q4", "Participation in outreach camp & hospital promotion activities - 5 points /Camp,Activity", 25, true),
            new("service_q5", "Discharges responsibilities allocated by HOD / COO / MS or DMS / Dean / VC", 10, false)
        ]),
        new("research", "Research",
        [
            new("research_q1", "Publications Published (not just accepted) between Apr - Dec 26 only", 40, true),
            new("research_q2", "New Projects sanctioned between Apr 2025 - Mar 2026 only", 20, true),
            new("research_q3", "Paper / Poster presented between Apr - Dec 2026 only", 10, true),
            new("research_q4", "New Thesis student (MSc,MPT, MD/MS, DNB, PhD) taken (as Guide / Co-Guide) between Apr - Dec 2026 only", 25, true),
            new("research_q5", "Patent / Copyright received between Apr -Dec 2026 only", 5, true)
        ]),
        new("administration", "Administration",
        [
            new("administration_q1", "Assoc Dean, MS, Dy MS, Chief Warden, Admission Officer, Dy Controller of Exam, HOD,", 20, true),
            new("administration_q2", "Coordinator (MEU/Allied Health/any other), Chairperson/CoChair (IPC/POSH/FSCDC/ Malpractice/Website/Infection control/BOS/any other), Member Secretary (IEC/any other committee), Warden, Asst Controller of Exams", 10, true),
            new("administration_q3", "University/College Coordinator of IQAC / NIRF / NAAC / NMC", 15, true),
            new("administration_q4", "Member (IQAC/ NIRF/ NAAC / NMC / MEU / IRC / URC / IEC / IPC/ POSH / Greivance Cell / Anti ragging / Malpractice / Any Enquiry Committee / Website / Cocurricular Committee / Any other committee) - 5 points / committee", 30, true),
            new("administration_q5", "Coordinator/MC/Member (Organising committee of Convocation, Conference, College Day,or any other) / Additional work (eg LO) of Dept / College / University etc - 5 per event/work", 25, true)
        ]),
        new("competencies", "Competencies",
        [
            new("competencies_q1", "Creativity and Innovation - 4 points per creativity/innovation", 10, true),
            new("competencies_q2", "Ability to Influence and Impact - 4 points per impact", 10, true),
            new("competencies_q3", "Teamwork, Human Relations - 4 points per work done", 10, true),
            new("competencies_q4", "Planning and Organising - 4 points per organising work", 10, true),
            new("competencies_q5", "Resource Management People Development - 4 points per activity done", 10, true),
            new("competencies_q6", "Loyalty to the Institution", 10, true),
            new("competencies_q7", "Integrity (work Ethics)", 10, false),
            new("competencies_q8", "Customer Focus (Promptness in student and patient centered issues)", 10, false),
            new("competencies_q9", "Communication Skills", 10, false),
            new("competencies_q10", "Leadership", 10, false)
        ])
    ];

    /// <summary>
    /// Reads the bank from <paramref name="path"/>, or from <see cref="DefaultPath"/> found by walking
    /// up from the running assembly. Falls back to <see cref="BuiltIn"/> when the file is missing or
    /// cannot be parsed, so seeding never depends on an untracked file being present.
    /// </summary>
    public static IReadOnlyList<BankSection> Load(string? path = null)
    {
        var resolved = path ?? ResolveDefaultPath();

        if (resolved is null)
        {
            return BuiltIn;
        }

        try
        {
            return Parse(File.ReadAllText(resolved));
        }
        catch (IOException)
        {
            return BuiltIn;
        }
        catch (UnauthorizedAccessException)
        {
            return BuiltIn;
        }
        catch (JsonException)
        {
            return BuiltIn;
        }
    }

    /// <summary>
    /// Parses the bank document. Question names are generated from the section id and the question's
    /// position, because the source numbers repeat (COMPETENCIES has two question 10s and no 8).
    /// </summary>
    public static IReadOnlyList<BankSection> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = JsonDocument.Parse(json);

        if (!document.RootElement.TryGetProperty("sections", out var sections) ||
            sections.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The question bank has no 'sections' array.");
        }

        var parsed = new List<BankSection>();

        foreach (var section in sections.EnumerateArray())
        {
            var name = section.TryGetProperty("section", out var nameElement)
                ? nameElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new JsonException("A question bank section has no name.");
            }

            var id = Normalise(name);

            if (!section.TryGetProperty("questions", out var questions) ||
                questions.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException($"The '{name}' section has no questions array.");
            }

            var parsedQuestions = new List<BankQuestion>();
            var position = 0;

            foreach (var question in questions.EnumerateArray())
            {
                position++;

                var label = question.TryGetProperty("parameter", out var parameter)
                    ? parameter.GetString()
                    : null;

                if (string.IsNullOrWhiteSpace(label))
                {
                    throw new JsonException($"Question {position} of '{name}' has no parameter text.");
                }

                if (!question.TryGetProperty("Mark", out var mark) || mark.ValueKind != JsonValueKind.Number)
                {
                    throw new JsonException($"Question {position} of '{name}' has no mark.");
                }

                var attachmentRequired =
                    question.TryGetProperty("Attachments", out var attachments) &&
                    attachments.ValueKind == JsonValueKind.Object &&
                    attachments.TryGetProperty("AttachmentRequired", out var required) &&
                    required.ValueKind == JsonValueKind.True;

                parsedQuestions.Add(new BankQuestion(
                    string.Create(CultureInfo.InvariantCulture, $"{id}_q{position}"),
                    Collapse(label),
                    mark.GetDecimal(),
                    attachmentRequired));
            }

            parsed.Add(new BankSection(
                id,
                string.Create(CultureInfo.InvariantCulture, $"{char.ToUpperInvariant(id[0])}{id[1..]}"),
                parsedQuestions));
        }

        if (parsed.Count == 0)
        {
            throw new JsonException("The question bank has no sections.");
        }

        return parsed;
    }

    private static string Normalise(string name)
    {
        var builder = new System.Text.StringBuilder(name.Length);

        foreach (var character in name.Trim())
        {
            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '_');
        }

        return builder.ToString();
    }

    private static string Collapse(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? ResolveDefaultPath()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);

            for (var depth = 0; directory is not null && depth < 8; depth++, directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "Docs", "pms_sections.json");

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
