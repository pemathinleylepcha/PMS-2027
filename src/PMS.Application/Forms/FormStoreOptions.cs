namespace PMS.Application.Forms;

/// <summary>
/// Which store holds form templates and submissions. Bound from the <c>Forms</c> configuration
/// section. The default is in-memory so a local run needs no database; <c>Sql</c> uses the EF Core
/// mapping on <c>PmsDbContext</c>.
/// </summary>
public sealed class FormStoreOptions
{
    public const string SectionName = "Forms";

    public string Provider { get; set; } = FormStoreProviders.InMemory;

    /// <summary>Where uploaded proof files are written. Must not be inside wwwroot.</summary>
    public string UploadDirectory { get; set; } = string.Empty;

    /// <summary>Largest accepted upload, in bytes. Defaults to 10 MB.</summary>
    public long MaxUploadBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Content types an upload may declare. Anything else is refused.</summary>
    public IList<string> AllowedContentTypes { get; set; } =
    [
        // Documents
        "application/pdf",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.oasis.opendocument.text",
        "application/rtf",
        "text/plain",

        // Spreadsheets
        "application/vnd.ms-excel",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.oasis.opendocument.spreadsheet",
        "text/csv",

        // Presentations
        "application/vnd.ms-powerpoint",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        "application/vnd.oasis.opendocument.presentation",

        // Images
        "image/png",
        "image/jpeg",
        "image/gif",
        "image/webp",
        "image/bmp",
        "image/tiff",
        "image/svg+xml"
    ];
}

/// <summary>The recognised <see cref="FormStoreOptions.Provider"/> values.</summary>
public static class FormStoreProviders
{
    public const string InMemory = "InMemory";
    public const string Sql = "Sql";

    public static bool IsSql(string provider) =>
        string.Equals(provider, Sql, StringComparison.OrdinalIgnoreCase);
}
