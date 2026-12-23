using System.Text.Json;
using PMS.Domain.Forms;

namespace PMS.UnitTests.Forms;

/// <summary>
/// Covers the schema parser and the submission validator. These are the server-side checks that stop
/// an unknown field type, a duplicate field or an out-of-range answer from being stored.
/// </summary>
public sealed class FormSchemaTests
{
    private const string ValidSchema = """
        {
          "formId": "employee-review",
          "version": 1,
          "title": "Employee Performance Review",
          "sections": [
            {
              "id": "employee-information",
              "title": "Employee Information",
              "fields": [
                { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true },
                { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
                { "name": "remarks", "type": "textarea", "label": "Remarks", "required": false, "maxLength": 2000 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void Parse_accepts_the_specification_example()
    {
        var result = FormSchema.Parse(ValidSchema);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        var schema = Assert.IsType<FormSchema>(result.Schema);

        Assert.Single(schema.Sections);
        Assert.Equal(3, schema.Fields.Count);

        var rating = Assert.IsType<FormField>(schema.FindField("performanceRating"));

        Assert.Equal(FormFieldType.Select, rating.Type);
        Assert.True(rating.Required);
        Assert.Equal(["1", "2", "3", "4", "5"], rating.Options);

        var name = Assert.IsType<FormField>(schema.FindField("employeeName"));

        Assert.True(name.ReadOnly);
    }

    [Fact]
    public void Parse_rejects_an_unknown_field_type()
    {
        var result = FormSchema.Parse(ValidSchema.Replace("\"type\": \"text\"", "\"type\": \"signature\"", StringComparison.Ordinal));

        Assert.False(result.IsValid);
        Assert.Contains("type must be one of", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_duplicate_field_names()
    {
        var result = FormSchema.Parse(ValidSchema.Replace("\"name\": \"remarks\"", "\"name\": \"performanceRating\"", StringComparison.Ordinal));

        Assert.False(result.IsValid);
        Assert.Contains("used more than once", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_a_select_without_options()
    {
        var result = FormSchema.Parse(ValidSchema.Replace(", \"options\": [1, 2, 3, 4, 5]", string.Empty, StringComparison.Ordinal));

        Assert.False(result.IsValid);
        Assert.Contains("options must be a non-empty array", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_malformed_json()
    {
        var result = FormSchema.Parse("{ \"sections\": [ ");

        Assert.False(result.IsValid);
        Assert.Contains("not valid JSON", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_a_form_with_no_sections()
    {
        var result = FormSchema.Parse("""{ "sections": [] }""");

        Assert.False(result.IsValid);
        Assert.Contains("at least one section", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_rejects_a_field_name_with_invalid_characters()
    {
        var result = FormSchema.Parse(ValidSchema.Replace("\"name\": \"remarks\"", "\"name\": \"remarks 1\"", StringComparison.Ordinal));

        Assert.False(result.IsValid);
        Assert.Contains("must start with a letter", string.Join(" ", result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_accepts_a_valid_payload()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""
            { "performanceRating": 4, "remarks": "Solid year." }
            """));

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateSubmission_reports_missing_required_fields()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""{ "remarks": "No rating." }"""));

        Assert.True(errors.ContainsKey("performanceRating"));
        Assert.Contains("required", string.Join(" ", errors["performanceRating"]), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_rejects_an_unknown_field()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""
            { "performanceRating": 4, "injected": "value" }
            """));

        Assert.True(errors.ContainsKey("injected"));
        Assert.Contains("not part of the form", string.Join(" ", errors["injected"]), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_rejects_a_value_outside_the_options()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""{ "performanceRating": 9 }"""));

        Assert.True(errors.ContainsKey("performanceRating"));
        Assert.Contains("listed options", string.Join(" ", errors["performanceRating"]), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_rejects_a_read_only_field()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""
            { "performanceRating": 4, "employeeName": "Someone Else" }
            """));

        Assert.True(errors.ContainsKey("employeeName"));
        Assert.Contains("read-only", string.Join(" ", errors["employeeName"]), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_rejects_a_wrong_json_kind()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers("""
            { "performanceRating": 4, "remarks": 12 }
            """));

        Assert.True(errors.ContainsKey("remarks"));
        Assert.Contains("must be text", string.Join(" ", errors["remarks"]), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateSubmission_rejects_text_over_the_maximum_length()
    {
        var schema = ParseValidSchema();

        var errors = schema.ValidateSubmission(Answers($$"""
            { "performanceRating": 4, "remarks": "{{new string('x', 2001)}}" }
            """));

        Assert.True(errors.ContainsKey("remarks"));
        Assert.Contains("cannot be longer", string.Join(" ", errors["remarks"]), StringComparison.Ordinal);
    }

    private static FormSchema ParseValidSchema()
    {
        var result = FormSchema.Parse(ValidSchema);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        return Assert.IsType<FormSchema>(result.Schema);
    }

    private static Dictionary<string, JsonElement> Answers(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement
            .EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.Clone(), StringComparer.Ordinal);
    }
}
