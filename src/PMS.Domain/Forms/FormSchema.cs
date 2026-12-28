using System.Globalization;
using System.Text.Json;

namespace PMS.Domain.Forms;

/// <summary>
/// A parsed, validated form configuration. Parsing is the only way to obtain an instance, so any
/// <see cref="FormSchema"/> in hand has already passed the structural checks.
/// </summary>
public sealed class FormSchema
{
    public const int MaxSections = 50;
    public const int MaxFields = 200;
    public const int MaxOptions = 100;
    public const int MaxTextLength = 10000;
    public const decimal MaxMarksLimit = 1000m;

    private readonly Dictionary<string, FormField> _fieldsByName;

    private FormSchema(IReadOnlyList<FormSection> sections, DateOnly? dueDate)
    {
        Sections = sections;
        Fields = sections.SelectMany(section => section.Fields).ToArray();
        DueDate = dueDate;
        _fieldsByName = Fields.ToDictionary(field => field.Name, StringComparer.Ordinal);
    }

    public IReadOnlyList<FormSection> Sections { get; }

    /// <summary>Every field in the form, flattened in section order.</summary>
    public IReadOnlyList<FormField> Fields { get; }

    /// <summary>The date the form is due, when the template declares one.</summary>
    public DateOnly? DueDate { get; }

    /// <summary>Sum of every field's marks, or zero when nothing is marked.</summary>
    public decimal TotalMarks => Fields.Sum(item => item.MaxMarks ?? 0m);

    /// <summary>True when at least one field carries marks, so a total is worth showing.</summary>
    public bool IsMarked => TotalMarks > 0m;

    public FormField? FindField(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return _fieldsByName.GetValueOrDefault(name);
    }

    /// <summary>
    /// Parses and validates a template configuration. Errors are keyed by JSON path so an author can
    /// see exactly which node is wrong.
    /// </summary>
    public static FormSchemaParseResult Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return FormSchemaParseResult.Failure(["The form schema is empty."]);
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return FormSchemaParseResult.Failure(["The form schema is not valid JSON."]);
        }

        using (document)
        {
            return ParseRoot(document.RootElement);
        }
    }

    /// <summary>
    /// Validates submitted answers against this schema. Unknown fields, read-only fields, missing
    /// required values, wrong JSON kinds and values outside a select's options are all rejected here,
    /// independently of anything the client did.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> ValidateSubmission(
        IReadOnlyDictionary<string, JsonElement> values,
        bool requireProof = true)
    {
        ArgumentNullException.ThrowIfNull(values);

        var errors = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (name, value) in values)
        {
            var field = FindField(name);

            if (field is null)
            {
                AddError(errors, name, "This field is not part of the form.");
                continue;
            }

            if (!requireProof && field.Type == FormFieldType.Proof)
            {
                continue;
            }

            if (field.ReadOnly)
            {
                AddError(errors, name, "This field is read-only and is supplied by the server.");
                continue;
            }

            ValidateValue(field, value, errors);
        }

        foreach (var field in Fields)
        {
            if (!field.Required || field.ReadOnly)
            {
                continue;
            }

            if (!requireProof && field.Type == FormFieldType.Proof)
            {
                continue;
            }

            if (!values.TryGetValue(field.Name, out var value) || IsEmpty(value))
            {
                AddError(errors, field.Name, "This field is required.");
            }
        }

        return errors.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);
    }

    private static FormSchemaParseResult ParseRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return FormSchemaParseResult.Failure(["The form schema must be a JSON object."]);
        }

        if (!root.TryGetProperty("sections", out var sectionsElement) || sectionsElement.ValueKind != JsonValueKind.Array)
        {
            return FormSchemaParseResult.Failure(["The form schema must contain a 'sections' array."]);
        }

        var errors = new List<string>();
        var sections = new List<FormSection>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var sectionIndex = 0;

        foreach (var sectionElement in sectionsElement.EnumerateArray())
        {
            var path = $"sections[{sectionIndex}]";
            sectionIndex++;

            if (TryReadSection(sectionElement, path, names, errors) is { } section)
            {
                sections.Add(section);
            }
        }

        if (sectionsElement.GetArrayLength() == 0)
        {
            errors.Add("The form schema must contain at least one section.");
        }

        if (sectionsElement.GetArrayLength() > MaxSections)
        {
            errors.Add($"A form cannot have more than {MaxSections} sections.");
        }

        if (names.Count > MaxFields)
        {
            errors.Add($"A form cannot have more than {MaxFields} fields.");
        }

        ValidateWeightages(sections, errors);

        // Read the due date before deciding, so an invalid value fails the parse instead of being
        // added to a list that has already been checked.
        var dueDate = ReadDueDate(root, errors);

        return errors.Count > 0
            ? FormSchemaParseResult.Failure(errors)
            : FormSchemaParseResult.Success(new FormSchema(sections, dueDate));
    }

    /// <summary>
    /// A marked form must weight every section and the weights must total 100, otherwise a score out of
    /// 100 is meaningless. A form with no weightage at all is unmarked and passes.
    /// </summary>
    private static void ValidateWeightages(List<FormSection> sections, List<string> errors)
    {
        var weighted = sections.Count(section => section.Weightage is not null);

        if (weighted == 0)
        {
            return;
        }

        if (weighted != sections.Count)
        {
            errors.Add("Every section must declare a weightage when any section does.");
            return;
        }

        var total = sections.Sum(section => section.Weightage ?? 0);

        if (total != 100)
        {
            errors.Add($"Section weightages must total 100, but they total {total}.");
        }
    }

    /// <summary>
    /// Reads the optional due date. An unparseable value is an error rather than a silent null, so an
    /// author is told instead of the header quietly losing its date.
    /// </summary>
    private static DateOnly? ReadDueDate(JsonElement root, List<string> errors)
    {
        var text = ReadString(root, "dueDate");

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            errors.Add("dueDate must be a date in yyyy-MM-dd format.");
            return null;
        }

        return date;
    }

    private static FormSection? TryReadSection(
        JsonElement element,
        string path,
        HashSet<string> names,
        List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{path} must be an object.");
            return null;
        }

        var title = ReadString(element, "title");

        if (string.IsNullOrWhiteSpace(title))
        {
            errors.Add($"{path}.title is required.");
            return null;
        }

        if (!element.TryGetProperty("fields", out var fieldsElement) || fieldsElement.ValueKind != JsonValueKind.Array)
        {
            errors.Add($"{path}.fields must be an array.");
            return null;
        }

        var id = ReadString(element, "id");
        var fields = new List<FormField>();
        var fieldIndex = 0;

        foreach (var fieldElement in fieldsElement.EnumerateArray())
        {
            var fieldPath = $"{path}.fields[{fieldIndex}]";
            fieldIndex++;

            if (TryReadField(fieldElement, fieldPath, names, errors) is { } field)
            {
                fields.Add(field);
            }
        }

        if (fields.Count == 0)
        {
            errors.Add($"{path}.fields must contain at least one field.");
            return null;
        }

        var weightage = ReadInt(element, "weightage");

        if (weightage is < 0 or > 100)
        {
            errors.Add($"{path}.weightage must be between 0 and 100.");
            return null;
        }

        return new FormSection(
            string.IsNullOrWhiteSpace(id) ? $"section-{path}" : id,
            title,
            fields)
        {
            Weightage = weightage
        };
    }

    private static FormField? TryReadField(
        JsonElement element,
        string path,
        HashSet<string> names,
        List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{path} must be an object.");
            return null;
        }

        var name = ReadString(element, "name");

        if (string.IsNullOrWhiteSpace(name) || !IsValidFieldName(name))
        {
            errors.Add($"{path}.name must start with a letter and contain only letters, digits and underscores.");
            return null;
        }

        if (!names.Add(name))
        {
            errors.Add($"{path}.name '{name}' is used more than once.");
            return null;
        }

        var label = ReadString(element, "label");

        if (string.IsNullOrWhiteSpace(label))
        {
            errors.Add($"{path}.label is required.");
            return null;
        }

        if (!FormFieldTypes.TryParse(ReadString(element, "type"), out var type))
        {
            errors.Add($"{path}.type must be one of: {string.Join(", ", FormFieldTypes.All)}.");
            return null;
        }

        var options = ReadOptions(element, path, type, errors);

        if (options is null)
        {
            return null;
        }

        var maxLength = ReadInt(element, "maxLength");

        if (maxLength is <= 0 or > MaxTextLength)
        {
            errors.Add($"{path}.maxLength must be between 1 and {MaxTextLength}.");
            return null;
        }

        var proofModes = ReadProofModes(element, path, type, errors);

        if (proofModes is null)
        {
            return null;
        }

        var maxMarks = ReadDecimal(element, "maxMarks");

        if (maxMarks is <= 0m or > MaxMarksLimit)
        {
            errors.Add($"{path}.maxMarks must be greater than 0 and at most {MaxMarksLimit}.");
            return null;
        }

        return new FormField(
            name,
            type,
            label,
            ReadBool(element, "required"),
            ReadBool(element, "readOnly"),
            maxLength,
            options)
        {
            ProofModes = proofModes,
            MaxMarks = maxMarks
        };
    }

    /// <summary>
    /// Reads the accepted proof kinds. A proof field with no <c>proofModes</c> accepts both, which keeps
    /// a hand-written schema working; any other type must not declare them at all.
    /// </summary>
    private static List<string>? ReadProofModes(
        JsonElement element,
        string path,
        FormFieldType type,
        List<string> errors)
    {
        if (type != FormFieldType.Proof)
        {
            if (element.TryGetProperty("proofModes", out _))
            {
                errors.Add($"{path}.proofModes is only valid on a proof field.");
                return null;
            }

            return [];
        }

        if (!element.TryGetProperty("proofModes", out var modesElement))
        {
            return [.. FormProofKinds.All];
        }

        if (modesElement.ValueKind != JsonValueKind.Array || modesElement.GetArrayLength() == 0)
        {
            errors.Add($"{path}.proofModes must be a non-empty array of: {string.Join(", ", FormProofKinds.All)}.");
            return null;
        }

        var modes = new List<string>();

        foreach (var mode in modesElement.EnumerateArray())
        {
            var text = mode.ValueKind == JsonValueKind.String ? mode.GetString() : null;

            if (!FormProofKinds.IsKnown(text))
            {
                errors.Add($"{path}.proofModes must contain only: {string.Join(", ", FormProofKinds.All)}.");
                return null;
            }

            var canonical = string.Equals(text, FormProofKinds.Upload, StringComparison.OrdinalIgnoreCase)
                ? FormProofKinds.Upload
                : FormProofKinds.Link;

            if (!modes.Contains(canonical, StringComparer.Ordinal))
            {
                modes.Add(canonical);
            }
        }

        return modes;
    }

    private static List<string>? ReadOptions(
        JsonElement element,
        string path,
        FormFieldType type,
        List<string> errors)
    {
        var options = new List<string>();

        if (type != FormFieldType.Select)
        {
            return options;
        }

        if (!element.TryGetProperty("options", out var optionsElement)
            || optionsElement.ValueKind != JsonValueKind.Array
            || optionsElement.GetArrayLength() == 0)
        {
            errors.Add($"{path}.options must be a non-empty array for a select field.");
            return null;
        }

        if (optionsElement.GetArrayLength() > MaxOptions)
        {
            errors.Add($"{path}.options cannot contain more than {MaxOptions} entries.");
            return null;
        }

        foreach (var option in optionsElement.EnumerateArray())
        {
            var text = option.ValueKind switch
            {
                JsonValueKind.String => option.GetString(),
                JsonValueKind.Number => option.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            };

            if (string.IsNullOrWhiteSpace(text))
            {
                errors.Add($"{path}.options must contain only strings, numbers or booleans.");
                return null;
            }

            options.Add(text);
        }

        return options;
    }

    private static void ValidateValue(
        FormField field,
        JsonElement value,
        IDictionary<string, List<string>> errors)
    {
        if (IsEmpty(value))
        {
            return;
        }

        switch (field.Type)
        {
            case FormFieldType.Text:
            case FormFieldType.TextArea:
            case FormFieldType.Email:
                ValidateText(field, value, errors);
                break;
            case FormFieldType.Number:
                if (value.ValueKind != JsonValueKind.Number)
                {
                    AddError(errors, field.Name, "This field must be a number.");
                    break;
                }

                // A marked field is a score, so it cannot exceed its own maximum or go negative.
                if (field.MaxMarks is { } maxMarks
                    && value.TryGetDecimal(out var score)
                    && (score < 0m || score > maxMarks))
                {
                    AddError(errors, field.Name, $"This score must be between 0 and {maxMarks}.");
                }

                break;
            case FormFieldType.Checkbox:
                if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    AddError(errors, field.Name, "This field must be true or false.");
                }

                break;
            case FormFieldType.Date:
                if (value.ValueKind != JsonValueKind.String
                    || !DateOnly.TryParseExact(
                        value.GetString(),
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out _))
                {
                    AddError(errors, field.Name, "This field must be a date in yyyy-MM-dd format.");
                }

                break;
            case FormFieldType.Select:
                ValidateSelect(field, value, errors);
                break;
            case FormFieldType.Proof:
                ValidateProof(field, value, errors);
                break;
            default:
                AddError(errors, field.Name, "This field type is not supported.");
                break;
        }
    }

    private static void ValidateText(
        FormField field,
        JsonElement value,
        IDictionary<string, List<string>> errors)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            AddError(errors, field.Name, "This field must be text.");
            return;
        }

        var text = value.GetString() ?? string.Empty;

        if (text.Length > (field.MaxLength ?? MaxTextLength))
        {
            AddError(errors, field.Name, $"This field cannot be longer than {field.MaxLength ?? MaxTextLength} characters.");
            return;
        }

        if (field.Type == FormFieldType.Email && !text.Contains('@', StringComparison.Ordinal))
        {
            AddError(errors, field.Name, "This field must be an email address.");
        }
    }

    private static void ValidateProof(
        FormField field,
        JsonElement value,
        IDictionary<string, List<string>> errors)
    {
        if (!FormProof.TryRead(value, out var proof, out var error))
        {
            AddError(errors, field.Name, error ?? "This field must be a proof.");
            return;
        }

        if (field.ProofModes.Count > 0
            && !field.ProofModes.Contains(proof.Kind, StringComparer.OrdinalIgnoreCase))
        {
            AddError(
                errors,
                field.Name,
                $"This field accepts only: {string.Join(", ", field.ProofModes)}.");
        }
    }

    private static void ValidateSelect(
        FormField field,
        JsonElement value,
        IDictionary<string, List<string>> errors)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };

        if (text is null)
        {
            AddError(errors, field.Name, "This field must be one of the listed options.");
            return;
        }

        if (!field.Options.Contains(text, StringComparer.Ordinal))
        {
            AddError(errors, field.Name, "This field must be one of the listed options.");
        }
    }

    private static bool IsEmpty(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => true,
            JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()),
            JsonValueKind.Array => value.GetArrayLength() == 0,
            JsonValueKind.Object => !value.EnumerateObject().Any(),
            _ => false
        };

    private static void AddError(IDictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }

    private static bool IsValidFieldName(string name)
    {
        if (name.Length == 0 || !char.IsAsciiLetter(name[0]))
        {
            return false;
        }

        foreach (var character in name)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool ReadBool(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.True;

    private static int? ReadInt(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static decimal? ReadDecimal(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }
}
