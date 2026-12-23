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
}

/// <summary>The recognised <see cref="FormStoreOptions.Provider"/> values.</summary>
public static class FormStoreProviders
{
    public const string InMemory = "InMemory";
    public const string Sql = "Sql";

    public static bool IsSql(string provider) =>
        string.Equals(provider, Sql, StringComparison.OrdinalIgnoreCase);
}
