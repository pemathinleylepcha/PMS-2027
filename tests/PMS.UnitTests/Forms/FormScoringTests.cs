using System.Text.Json;
using PMS.Application.Seeding;
using PMS.Domain.Forms;

namespace PMS.UnitTests.Forms;

/// <summary>
/// Covers the weighted scoring rule and the ten seeded variants: every variant must parse, its
/// weightages must total 100, and a section's weighted contribution must be its ratio times its weight.
/// </summary>
public sealed class FormScoringTests
{
    private const string WeightedSchema = """
        {
          "sections": [
            {
              "id": "teaching",
              "title": "Teaching",
              "weightage": 25,
              "fields": [
                { "name": "delivery", "type": "number", "label": "Delivery", "maxMarks": 20 },
                { "name": "material", "type": "number", "label": "Material", "maxMarks": 20 }
              ]
            },
            {
              "id": "research",
              "title": "Research",
              "weightage": 75,
              "fields": [
                { "name": "output", "type": "number", "label": "Output", "maxMarks": 60 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void Score_weights_each_section_by_its_share()
    {
        var schema = FormSchema.Parse(WeightedSchema).Schema!;

        var score = FormScoring.Score(schema, Answers(("delivery", 20), ("material", 10), ("output", 30)));

        Assert.Equal(2, score.Sections.Count);

        var teaching = score.Sections[0];

        Assert.Equal(25, teaching.Weightage);
        Assert.Equal(30m, teaching.Earned);
        Assert.Equal(40m, teaching.Max);
        Assert.Equal(18.75m, teaching.Weighted);

        var research = score.Sections[1];

        Assert.Equal(37.5m, research.Weighted);

        Assert.Equal(56.25m, score.Total);
        Assert.Equal(100m, score.MaxTotal);
        Assert.Equal(56.25m, score.Percentage);
    }

    [Fact]
    public void Score_treats_a_missing_or_blank_answer_as_zero()
    {
        var schema = FormSchema.Parse(WeightedSchema).Schema!;

        var score = FormScoring.Score(schema, Answers(("delivery", 20)));

        Assert.Equal(12.5m, score.Sections[0].Weighted);
        Assert.Equal(0m, score.Sections[1].Weighted);
        Assert.Equal(12.5m, score.Total);
    }

    [Fact]
    public void Score_caps_an_answer_at_the_field_maximum()
    {
        var schema = FormSchema.Parse(WeightedSchema).Schema!;

        var score = FormScoring.Score(schema, Answers(("delivery", 999), ("material", 20), ("output", 60)));

        Assert.Equal(40m, score.Sections[0].Earned);
        Assert.Equal(25m, score.Sections[0].Weighted);
        Assert.Equal(100m, score.Total);
    }

    [Fact]
    public void Parse_rejects_weightages_that_do_not_total_one_hundred()
    {
        var result = FormSchema.Parse("""
            {
              "sections": [
                { "title": "A", "weightage": 25, "fields": [ { "name": "a", "type": "number", "label": "A", "maxMarks": 10 } ] },
                { "title": "B", "weightage": 25, "fields": [ { "name": "b", "type": "number", "label": "B", "maxMarks": 10 } ] }
              ]
            }
            """);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("total 100", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_rejects_a_form_where_only_some_sections_are_weighted()
    {
        var result = FormSchema.Parse("""
            {
              "sections": [
                { "title": "A", "weightage": 100, "fields": [ { "name": "a", "type": "number", "label": "A", "maxMarks": 10 } ] },
                { "title": "B", "fields": [ { "name": "b", "type": "number", "label": "B", "maxMarks": 10 } ] }
              ]
            }
            """);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Every section must declare a weightage", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_seeded_variant_parses_and_totals_one_hundred()
    {
        Assert.Equal(19, SeedForms.All.Count);

        foreach (var (variant, schemaJson) in SeedForms.All)
        {
            var result = FormSchema.Parse(schemaJson);

            Assert.True(result.IsValid, $"{variant.Key}: {string.Join(" ", result.Errors)}");

            var schema = result.Schema!;

            Assert.Equal(100, schema.Sections.Sum(section => section.Weightage ?? 0));
            Assert.True(schema.IsMarked, variant.Key);
            Assert.NotEmpty(schema.Sections);
        }
    }

    [Fact]
    public void The_teaching_only_variant_omits_the_research_section()
    {
        var variant = SeedForms.Variants.Single(item => item.Key == "appraisal-teaching-only");
        var schema = FormSchema.Parse(SeedForms.BuildSchema(variant)).Schema!;

        Assert.DoesNotContain(schema.Sections, section => section.Id == "research");
        Assert.Equal(4, schema.Sections.Count);
        Assert.Equal(100, schema.Sections.Sum(section => section.Weightage ?? 0));
    }

    [Fact]
    public void Variants_share_the_master_questions_and_differ_only_in_weightage()
    {
        var assistant = FormSchema.Parse(SeedForms.BuildSchema(SeedForms.Variants[0])).Schema!;
        var professor = FormSchema.Parse(SeedForms.BuildSchema(SeedForms.Variants[2])).Schema!;

        Assert.Equal(
            assistant.Fields.Select(item => item.Name).Order(StringComparer.Ordinal),
            professor.Fields.Select(item => item.Name).Order(StringComparer.Ordinal));

        Assert.Equal(30, assistant.Sections[0].Weightage);
        Assert.Equal(25, professor.Sections[0].Weightage);
    }

    [Fact]
    public void The_institute_form_codes_carry_the_published_weightages()
    {
        var expected = new Dictionary<string, (int Academic, int Service, int Research, int Administration, int Competencies)>(StringComparer.Ordinal)
        {
            ["ncap001"] = (25, 0, 35, 30, 10),
            ["ncap002"] = (25, 0, 45, 20, 10),
            ["ncap003"] = (35, 0, 45, 10, 10),
            ["ncap004"] = (20, 0, 45, 25, 10),
            ["cap001"] = (20, 35, 15, 20, 10),
            ["cap002"] = (20, 25, 15, 30, 10),
            ["cap003"] = (30, 30, 20, 10, 10),
            ["cap004"] = (30, 25, 20, 15, 10),
            ["cap005"] = (40, 0, 40, 10, 10)
        };

        foreach (var (key, weights) in expected)
        {
            var variant = SeedForms.Variants.Single(item => item.Key == key);
            var schema = FormSchema.Parse(SeedForms.BuildSchema(variant)).Schema!;

            Assert.Equal(100, schema.Sections.Sum(section => section.Weightage ?? 0));

            var bySection = schema.Sections.ToDictionary(section => section.Id, section => section.Weightage ?? 0, StringComparer.Ordinal);

            Assert.Equal(weights.Academic, bySection["academic"]);
            Assert.Equal(weights.Research, bySection["research"]);
            Assert.Equal(weights.Administration, bySection["administration"]);
            Assert.Equal(weights.Competencies, bySection["competencies"]);

            if (weights.Service == 0)
            {
                Assert.DoesNotContain("service", bySection.Keys);
            }
            else
            {
                Assert.Equal(weights.Service, bySection["service"]);
            }
        }
    }

    private static Dictionary<string, JsonElement> Answers(params (string Name, decimal Value)[] values)
    {
        var answers = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var (name, value) in values)
        {
            answers[name] = JsonSerializer.SerializeToElement(value);
        }

        return answers;
    }
}
