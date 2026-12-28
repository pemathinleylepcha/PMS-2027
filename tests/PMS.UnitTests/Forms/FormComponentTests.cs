using System.Text.Json;
using PMS.Domain.Forms;

namespace PMS.UnitTests.Forms;

/// <summary>
/// Covers the component field types: the aliases a template may use, decimal numbers (totals are
/// floating point because averages and medians are computed from them), and proof answers, which are
/// either a link or a reference to an upload.
/// </summary>
public sealed class FormComponentTests
{
    private const string ComponentSchema = """
        {
          "sections": [
            {
              "id": "section-one",
              "title": "Section One",
              "fields": [
                { "name": "questionOne", "type": "input-text", "label": "Question one" },
                { "name": "score", "type": "input-number", "label": "Score" },
                { "name": "evidence", "type": "proof", "label": "Evidence", "proofModes": ["link"] },
                { "name": "attachment", "type": "proof", "label": "Attachment" },
                { "name": "remark", "type": "remark", "label": "Remark", "maxLength": 500 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void Parse_maps_the_component_aliases_to_their_types()
    {
        var result = FormSchema.Parse(ComponentSchema);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        var schema = Assert.IsType<FormSchema>(result.Schema);

        Assert.Equal(FormFieldType.Text, schema.FindField("questionOne")!.Type);
        Assert.Equal(FormFieldType.Number, schema.FindField("score")!.Type);
        Assert.Equal(FormFieldType.Proof, schema.FindField("evidence")!.Type);
        Assert.Equal(FormFieldType.TextArea, schema.FindField("remark")!.Type);
    }

    [Fact]
    public void Parse_defaults_a_proof_to_both_modes_and_honours_an_explicit_list()
    {
        var schema = Assert.IsType<FormSchema>(FormSchema.Parse(ComponentSchema).Schema);

        Assert.Equal(["link"], schema.FindField("evidence")!.ProofModes);
        Assert.Equal(["upload", "link"], schema.FindField("attachment")!.ProofModes);
    }

    [Fact]
    public void Parse_rejects_proof_modes_on_a_field_that_is_not_a_proof()
    {
        var json = ComponentSchema.Replace(
            "\"label\": \"Question one\"",
            "\"label\": \"Question one\", \"proofModes\": [\"link\"]",
            StringComparison.Ordinal);

        var result = FormSchema.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("proofModes", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_rejects_an_unknown_proof_mode()
    {
        var json = ComponentSchema.Replace("[\"link\"]", "[\"carrier-pigeon\"]", StringComparison.Ordinal);

        var result = FormSchema.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("proofModes", StringComparison.Ordinal));
    }

    [Fact]
    public void Submission_accepts_a_decimal_number()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(Answers(("score", Number(3.75m))));

        Assert.Empty(errors);
    }

    [Fact]
    public void Submission_accepts_an_https_link_proof()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(
            Answers(("evidence", Proof("link", "https://example.org/reference"))));

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/relative/path")]
    [InlineData("https://user:secret@example.org/x")]
    public void Submission_rejects_a_link_that_is_not_a_plain_http_url(string url)
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(Answers(("evidence", Proof("link", url))));

        Assert.Contains("evidence", errors.Keys, StringComparer.Ordinal);
    }

    [Fact]
    public void Submission_rejects_an_upload_when_the_field_accepts_links_only()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(
            Answers(("evidence", Proof("upload", fileId: Guid.CreateVersion7()))));

        Assert.Contains("evidence", errors.Keys, StringComparer.Ordinal);
    }

    [Fact]
    public void Submission_accepts_an_upload_reference_on_a_field_that_allows_it()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(
            Answers(("attachment", Proof("upload", fileId: Guid.CreateVersion7()))));

        Assert.Empty(errors);
    }

    [Fact]
    public void Submission_rejects_an_upload_without_a_file_id()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(Answers(("attachment", Proof("upload", fileId: null))));

        Assert.Contains("attachment", errors.Keys, StringComparer.Ordinal);
    }

    [Fact]
    public void An_appraiser_assessment_does_not_require_proof()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(
            Answers(("score", Number(3.75m))),
            requireProof: false);

        Assert.Empty(errors);
    }

    [Fact]
    public void An_appraiser_assessment_still_requires_the_other_fields()
    {
        var schema = ParseSchema();

        var errors = schema.ValidateSubmission(
            Answers(("score", Number(3.75m))),
            requireProof: false);

        Assert.DoesNotContain("score", errors.Keys, StringComparer.Ordinal);
    }

    private static FormSchema ParseSchema()
    {
        var result = FormSchema.Parse(ComponentSchema);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));

        return Assert.IsType<FormSchema>(result.Schema);
    }

    private static Dictionary<string, JsonElement> Answers(params (string Name, JsonElement Value)[] values) =>
        values.ToDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal);

    private static JsonElement Number(decimal value) =>
        JsonSerializer.SerializeToElement(value);

    private static JsonElement Proof(string kind, string? url = null, Guid? fileId = null)
    {
        var payload = new Dictionary<string, object?>(StringComparer.Ordinal) { ["kind"] = kind };

        if (url is not null)
        {
            payload["url"] = url;
        }

        if (fileId is not null)
        {
            payload["fileId"] = fileId.Value.ToString();
            payload["fileName"] = "evidence.pdf";
        }

        return JsonSerializer.SerializeToElement(payload);
    }
}
