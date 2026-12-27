using System.Globalization;
using System.Text.Json;
using PMS.Domain.Forms;

namespace PMS.Api.Models;

/// <summary>
/// Turns a posted HTML form into the answer object the schema validates. Only fields the schema declares
/// and the server does not supply are read, so an extra form key cannot reach the submission. A value
/// that does not fit its field is passed through unchanged and rejected by the schema, which keeps one
/// validation authority instead of two.
/// </summary>
public static class FormAnswerReader
{
    public static Dictionary<string, JsonElement> Read(
        FormSchema schema,
        IFormCollection form,
        IReadOnlyDictionary<string, Guid> uploads)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(uploads);

        var data = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        foreach (var field in schema.Fields)
        {
            if (field.ReadOnly)
            {
                continue;
            }

            switch (field.Type)
            {
                case FormFieldType.Checkbox:
                    data[field.Name] = JsonSerializer.SerializeToElement(form.ContainsKey(field.Name));
                    break;
                case FormFieldType.Number:
                    ReadNumber(field, form, data);
                    break;
                case FormFieldType.Proof:
                    ReadProof(field, form, uploads, data);
                    break;
                default:
                    ReadText(field, form, data);
                    break;
            }
        }

        return data;
    }

    private static void ReadText(FormField field, IFormCollection form, Dictionary<string, JsonElement> data)
    {
        var text = form[field.Name].ToString();

        if (!string.IsNullOrWhiteSpace(text))
        {
            data[field.Name] = JsonSerializer.SerializeToElement(text);
        }
    }

    private static void ReadNumber(FormField field, IFormCollection form, Dictionary<string, JsonElement> data)
    {
        var text = form[field.Name].ToString();

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // A decimal is a number; anything else is handed to the schema as text so it reports the error.
        data[field.Name] = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? JsonSerializer.SerializeToElement(number)
            : JsonSerializer.SerializeToElement(text);
    }

    private static void ReadProof(
        FormField field,
        IFormCollection form,
        IReadOnlyDictionary<string, Guid> uploads,
        Dictionary<string, JsonElement> data)
    {
        if (uploads.TryGetValue(field.Name, out var fileId))
        {
            data[field.Name] = JsonSerializer.SerializeToElement(new
            {
                kind = FormProofKinds.Upload,
                fileId = fileId.ToString()
            });

            return;
        }

        var url = form[$"{field.Name}_url"].ToString();

        if (!string.IsNullOrWhiteSpace(url))
        {
            data[field.Name] = JsonSerializer.SerializeToElement(new
            {
                kind = FormProofKinds.Link,
                url
            });
        }
    }
}
