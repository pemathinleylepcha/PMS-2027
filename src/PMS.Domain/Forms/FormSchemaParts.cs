namespace PMS.Domain.Forms;

/// <summary>A titled group of fields inside a form.</summary>
public sealed record FormSection(string Id, string Title, IReadOnlyList<FormField> Fields);

/// <summary>
/// One answerable field. <see cref="ReadOnly"/> marks a value the server supplies, so a client that
/// posts it is rejected rather than trusted.
/// </summary>
public sealed record FormField(
    string Name,
    FormFieldType Type,
    string Label,
    bool Required,
    bool ReadOnly,
    int? MaxLength,
    IReadOnlyList<string> Options);

/// <summary>
/// Outcome of parsing a template configuration. Either a schema or the list of problems that stopped
/// one from being produced — never both.
/// </summary>
public sealed class FormSchemaParseResult
{
    private FormSchemaParseResult(FormSchema? schema, IReadOnlyList<string> errors)
    {
        Schema = schema;
        Errors = errors;
    }

    public FormSchema? Schema { get; }

    public IReadOnlyList<string> Errors { get; }

    public bool IsValid => Schema is not null;

    public static FormSchemaParseResult Success(FormSchema schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        return new FormSchemaParseResult(schema, []);
    }

    public static FormSchemaParseResult Failure(IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        return new FormSchemaParseResult(null, errors);
    }
}
