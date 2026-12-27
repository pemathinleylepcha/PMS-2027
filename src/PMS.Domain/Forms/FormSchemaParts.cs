namespace PMS.Domain.Forms;

/// <summary>A titled group of fields inside a form.</summary>
public sealed record FormSection(string Id, string Title, IReadOnlyList<FormField> Fields)
{
    /// <summary>
    /// Share of the total mark this section carries, as a percentage. Null when the form is not
    /// marked, which keeps an unmarked form valid.
    /// </summary>
    public int? Weightage { get; init; }

    /// <summary>Sum of the section's field marks, or zero when nothing in it is marked.</summary>
    public decimal TotalMarks => Fields.Sum(item => item.MaxMarks ?? 0m);
}

/// <summary>
/// One answerable field. <see cref="ReadOnly"/> marks a value the server supplies, so a client that
/// posts it is rejected rather than trusted. <see cref="ProofModes"/> lists the accepted
/// <see cref="FormProofKinds"/> for a proof field and is empty for every other type.
/// </summary>
public sealed record FormField(
    string Name,
    FormFieldType Type,
    string Label,
    bool Required,
    bool ReadOnly,
    int? MaxLength,
    IReadOnlyList<string> Options)
{
    public IReadOnlyList<string> ProofModes { get; init; } = [];

    /// <summary>
    /// Maximum marks this field can score. Null when the field is not marked. A number field with
    /// marks renders as a score input bounded by this value.
    /// </summary>
    public decimal? MaxMarks { get; init; }
}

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
