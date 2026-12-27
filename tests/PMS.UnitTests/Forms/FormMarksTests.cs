using System.Text.Json;
using PMS.Domain.Forms;

namespace PMS.UnitTests.Forms;

/// <summary>
/// Covers the marked-assessment additions: a section weightage, a per-field maximum mark, the optional
/// due date, and the rule that a score cannot exceed its own maximum.
/// </summary>
public sealed class FormMarksTests
{
    private const string MarkedSchema = """
        {
          "title": "Employee Performance Assessment Form",
          "dueDate": "2026-12-31",
          "sections": [
            {
              "id": "technical",
              "title": "Technical Competence",
              "weightage": 40,
              "fields": [
                { "name": "coreTech", "type": "number", "label": "Core technologies", "required": true, "maxMarks": 20 },
                { "name": "problemSolving", "type": "number", "label": "Problem solving", "required": true, "maxMarks": 20 }
              ]
            },
            {
              "id": "communication",
              "title": "Communication Skills",
              "weightage": 30,
              "fields": [
                { "name": "communication", "type": "number", "label": "Communication", "maxMarks": 15 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void Parse_reads_weightage_marks_and_the_due_date()
    {
        var result = FormSchema.Parse(MarkedSchema);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        var schema = Assert.IsType<FormSchema>(result.Schema);

        Assert.Equal(new DateOnly(2026, 12, 31), schema.DueDate);
        Assert.True(schema.IsMarked);
        Assert.Equal(55m, schema.TotalMarks);

        Assert.Equal(40, schema.Sections[0].Weightage);
        Assert.Equal(40m, schema.Sections[0].TotalMarks);
        Assert.Equal(30, schema.Sections[1].Weightage);
        Assert.Equal(15m, schema.Sections[1].TotalMarks);

        Assert.Equal(20m, schema.FindField("coreTech")!.MaxMarks);
    }

    [Fact]
    public void Parse_leaves_an_unmarked_form_unmarked()
    {
        var result = FormSchema.Parse("""
            {
              "sections": [
                { "title": "Only", "fields": [ { "name": "note", "type": "text", "label": "Note" } ] }
              ]
            }
            """);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        var schema = Assert.IsType<FormSchema>(result.Schema);

        Assert.False(schema.IsMarked);
        Assert.Equal(0m, schema.TotalMarks);
        Assert.Null(schema.DueDate);
        Assert.Null(schema.Sections[0].Weightage);
        Assert.Null(schema.FindField("note")!.MaxMarks);
    }

    [Theory]
    [InlineData("""{ "sections": [ { "title": "S", "weightage": 101, "fields": [ { "name": "a", "type": "text", "label": "A" } ] } ] }""")]
    [InlineData("""{ "sections": [ { "title": "S", "weightage": -1, "fields": [ { "name": "a", "type": "text", "label": "A" } ] } ] }""")]
    public void Parse_rejects_a_weightage_outside_zero_to_one_hundred(string json)
    {
        var result = FormSchema.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("weightage", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1001")]
    public void Parse_rejects_a_max_marks_outside_the_allowed_range(string maxMarks)
    {
        var result = FormSchema.Parse($$"""
            {
              "sections": [
                { "title": "S", "fields": [ { "name": "a", "type": "number", "label": "A", "maxMarks": {{maxMarks}} } ] }
              ]
            }
            """);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("maxMarks", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_rejects_a_due_date_that_is_not_a_date()
    {
        var result = FormSchema.Parse("""
            {
              "dueDate": "31/12/2026",
              "sections": [
                { "title": "S", "fields": [ { "name": "a", "type": "text", "label": "A" } ] }
              ]
            }
            """);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("dueDate", StringComparison.Ordinal));
    }

    [Fact]
    public void Submission_accepts_a_score_at_the_maximum()
    {
        var schema = FormSchema.Parse(MarkedSchema).Schema!;

        var errors = schema.ValidateSubmission(new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            ["coreTech"] = JsonSerializer.SerializeToElement(20),
            ["problemSolving"] = JsonSerializer.SerializeToElement(0),
            ["communication"] = JsonSerializer.SerializeToElement(14.5m)
        });

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData(21)]
    [InlineData(-1)]
    public void Submission_rejects_a_score_outside_the_field_maximum(int score)
    {
        var schema = FormSchema.Parse(MarkedSchema).Schema!;

        var errors = schema.ValidateSubmission(new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            ["coreTech"] = JsonSerializer.SerializeToElement(score),
            ["problemSolving"] = JsonSerializer.SerializeToElement(10),
            ["communication"] = JsonSerializer.SerializeToElement(10)
        });

        Assert.True(errors.ContainsKey("coreTech"));
        Assert.Contains(errors["coreTech"], message => message.Contains("between 0 and 20", StringComparison.Ordinal));
    }

    [Fact]
    public void Submission_accepts_any_number_when_the_field_is_not_marked()
    {
        var schema = FormSchema.Parse("""
            {
              "sections": [
                { "title": "S", "fields": [ { "name": "count", "type": "number", "label": "Count" } ] }
              ]
            }
            """).Schema!;

        var errors = schema.ValidateSubmission(new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            ["count"] = JsonSerializer.SerializeToElement(9999)
        });

        Assert.Empty(errors);
    }
}
