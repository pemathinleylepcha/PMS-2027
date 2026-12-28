using PMS.Application.Seeding;

namespace PMS.UnitTests.Forms;

/// <summary>
/// The question bank is the source of every seeded form, so its sections must each total 100 marks
/// and its generated question names must be unique even where the source numbering repeats.
/// </summary>
public sealed class QuestionBankTests
{
    [Fact]
    public void Every_bank_section_totals_one_hundred_marks()
    {
        Assert.Equal(5, QuestionBank.BuiltIn.Count);

        foreach (var section in QuestionBank.BuiltIn)
        {
            Assert.Equal(100m, section.Questions.Sum(question => question.MaxMarks));
            Assert.NotEmpty(section.Questions);
        }
    }

    [Fact]
    public void Bank_question_names_are_unique_across_sections()
    {
        var names = QuestionBank.BuiltIn
            .SelectMany(section => section.Questions)
            .Select(question => question.Name)
            .ToList();

        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Parse_names_questions_by_position_when_the_source_numbers_repeat()
    {
        var bank = QuestionBank.Parse(
            """
            {
              "sections": [
                {
                  "section": "COMPETENCIES",
                  "questions": [
                    { "questionNo": 9, "parameter": "Communication   Skills", "Mark": 10, "Attachments": { "AttachmentRequired": false } },
                    { "questionNo": 10, "parameter": "Leadership", "Mark": 10, "Attachments": { "AttachmentRequired": true } }
                  ]
                }
              ]
            }
            """);

        var section = Assert.Single(bank);

        Assert.Equal("competencies", section.Id);
        Assert.Equal("Competencies", section.Title);
        Assert.Equal(["competencies_q1", "competencies_q2"], section.Questions.Select(question => question.Name));
        Assert.Equal("Communication Skills", section.Questions[0].Label);
        Assert.False(section.Questions[0].AttachmentRequired);
        Assert.True(section.Questions[1].AttachmentRequired);
    }

    [Fact]
    public void Load_falls_back_to_the_built_in_bank_when_the_file_is_missing()
    {
        var bank = QuestionBank.Load(Path.Combine(Path.GetTempPath(), "no-such-question-bank.json"));

        Assert.Equal(QuestionBank.BuiltIn.Count, bank.Count);
        Assert.Equal(QuestionBank.BuiltIn.Select(section => section.Id), bank.Select(section => section.Id));
    }

    [Fact]
    public void Parse_rejects_a_document_without_sections()
    {
        Assert.Throws<System.Text.Json.JsonException>(() => QuestionBank.Parse("""{ "source": "x" }"""));
    }
}
