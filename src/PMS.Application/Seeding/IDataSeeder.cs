namespace PMS.Application.Seeding;

/// <summary>What a seeding run did, so startup can log it and tests can assert on it.</summary>
public sealed record SeedResult(int UsersCreated, int UsersSkipped)
{
    public bool ChangedAnything => UsersCreated > 0;
}

/// <summary>
/// Populates a store with development or test data. Implementations must be idempotent: running twice
/// must not duplicate rows, because startup seeding runs on every launch.
/// </summary>
public interface IDataSeeder
{
    Task<SeedResult> SeedAsync(CancellationToken cancellationToken);
}
