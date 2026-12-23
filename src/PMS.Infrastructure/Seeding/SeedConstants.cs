namespace PMS.Infrastructure.Seeding;

/// <summary>Values written into audit columns by the seeders, so seeded rows are identifiable.</summary>
public static class SeedConstants
{
    /// <summary>Recorded in <c>CreatedBy</c> for every seeded row.</summary>
    public const string CreatedBy = "seed";
}
