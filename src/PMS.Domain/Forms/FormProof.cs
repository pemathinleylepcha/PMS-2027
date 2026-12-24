using System.Globalization;
using System.Text.Json;

namespace PMS.Domain.Forms;

/// <summary>The two ways a proof field can be answered.</summary>
public static class FormProofKinds
{
    public const string Upload = "upload";
    public const string Link = "link";

    /// <summary>Every accepted proof kind, in the order the API publishes them.</summary>
    public static IReadOnlyList<string> All { get; } = [Upload, Link];

    public static bool IsKnown(string? value) =>
        string.Equals(value, Upload, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, Link, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// A parsed proof answer: either a link to a reference or a reference to a stored upload. Parsing is
/// the only way to obtain one, so an instance in hand has already passed the shape checks.
/// </summary>
public sealed record FormProofValue(string Kind, string? Url, Guid? FileId, string? FileName)
{
    public bool IsUpload => string.Equals(Kind, FormProofKinds.Upload, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Shape rules for a proof answer. Ownership of an upload is checked by the service, which is the only
/// layer that can see the upload store; everything a value can be judged on by itself is judged here.
/// </summary>
public static class FormProof
{
    public const int MaxUrlLength = 2048;
    public const int MaxFileNameLength = 255;

    /// <summary>
    /// Reads a proof answer. A link must be an absolute http or https URL with no embedded credentials;
    /// an upload must carry a file id. Anything else is rejected with a message naming the problem.
    /// </summary>
    public static bool TryRead(JsonElement value, out FormProofValue proof, out string? error)
    {
        proof = null!;
        error = null;

        if (value.ValueKind != JsonValueKind.Object)
        {
            error = "This field must be an object with a 'kind' of upload or link.";
            return false;
        }

        var kind = ReadString(value, "kind");

        if (!FormProofKinds.IsKnown(kind))
        {
            error = $"This field must have a 'kind' of {string.Join(" or ", FormProofKinds.All)}.";
            return false;
        }

        if (string.Equals(kind, FormProofKinds.Link, StringComparison.OrdinalIgnoreCase))
        {
            return TryReadLink(value, out proof, out error);
        }

        return TryReadUpload(value, out proof, out error);
    }

    private static bool TryReadLink(JsonElement value, out FormProofValue proof, out string? error)
    {
        proof = null!;
        error = null;

        var url = ReadString(value, "url");

        if (string.IsNullOrWhiteSpace(url))
        {
            error = "A link proof must include a 'url'.";
            return false;
        }

        if (url.Length > MaxUrlLength)
        {
            error = $"A link cannot be longer than {MaxUrlLength} characters.";
            return false;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            error = "A link must be an absolute URL, for example https://example.org/reference.";
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            error = "A link must use http or https.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "A link cannot embed credentials.";
            return false;
        }

        proof = new FormProofValue(FormProofKinds.Link, uri.AbsoluteUri, null, null);

        return true;
    }

    private static bool TryReadUpload(JsonElement value, out FormProofValue proof, out string? error)
    {
        proof = null!;
        error = null;

        var fileId = ReadString(value, "fileId");

        if (string.IsNullOrWhiteSpace(fileId)
            || !Guid.TryParse(fileId, CultureInfo.InvariantCulture, out var id)
            || id == Guid.Empty)
        {
            error = "An upload proof must include the 'fileId' returned by the upload endpoint.";
            return false;
        }

        var fileName = ReadString(value, "fileName");

        if (fileName is { Length: > MaxFileNameLength })
        {
            error = $"A file name cannot be longer than {MaxFileNameLength} characters.";
            return false;
        }

        proof = new FormProofValue(FormProofKinds.Upload, null, id, fileName);

        return true;
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
