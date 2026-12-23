namespace PMS.Domain.Forms;

/// <summary>
/// The field types the platform can render. The set is closed on purpose: an unknown type in a
/// template is rejected rather than passed through to the client.
/// </summary>
public enum FormFieldType
{
    Text = 0,
    TextArea = 1,
    Number = 2,
    Select = 3,
    Checkbox = 4,
    Date = 5,
    Email = 6
}

/// <summary>JSON names for <see cref="FormFieldType"/> and the parser used by the schema validator.</summary>
public static class FormFieldTypes
{
    /// <summary>Every accepted type name, in the order the API publishes them.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "text",
        "textarea",
        "number",
        "select",
        "checkbox",
        "date",
        "email"
    ];

    /// <summary>Parses a type name case-insensitively. Numeric strings are not accepted.</summary>
    public static bool TryParse(string? value, out FormFieldType type)
    {
        switch (value?.ToUpperInvariant())
        {
            case "TEXT":
                type = FormFieldType.Text;
                return true;
            case "TEXTAREA":
                type = FormFieldType.TextArea;
                return true;
            case "NUMBER":
                type = FormFieldType.Number;
                return true;
            case "SELECT":
                type = FormFieldType.Select;
                return true;
            case "CHECKBOX":
                type = FormFieldType.Checkbox;
                return true;
            case "DATE":
                type = FormFieldType.Date;
                return true;
            case "EMAIL":
                type = FormFieldType.Email;
                return true;
            default:
                type = default;
                return false;
        }
    }
}
