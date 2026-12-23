namespace PMS.Application.Seeding;

/// <summary>
/// Controls whether and how development/test data is seeded at startup. Bound from the <c>Seed</c>
/// configuration section.
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>
    /// Seeds when true. Development also seeds by default, so local runs work with no configuration;
    /// set this explicitly to seed in any other environment.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Which store the seeder writes to. Must match the store the application is actually using, or the
    /// seeded rows will not be visible to the running API.
    /// </summary>
    public string Provider { get; set; } = SeedProviders.InMemory;

    /// <summary>
    /// Creates the schema with <c>EnsureCreated</c> before seeding. Development convenience for the SQL
    /// provider only; production must use migrations instead.
    /// </summary>
    public bool EnsureSchema { get; set; }
}

/// <summary>The recognised <see cref="SeedOptions.Provider"/> values.</summary>
public static class SeedProviders
{
    public const string InMemory = "InMemory";
    public const string Sql = "Sql";

    public static bool IsSql(string provider) =>
        string.Equals(provider, Sql, StringComparison.OrdinalIgnoreCase);
}
