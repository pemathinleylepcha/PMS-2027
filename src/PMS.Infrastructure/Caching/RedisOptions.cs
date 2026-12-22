namespace PMS.Infrastructure.Caching;

/// <summary>
/// Redis cache settings. When <see cref="ConnectionString"/> is empty the platform falls back to an
/// in-process cache so local development does not require Redis; MSSQL remains authoritative either way.
/// </summary>
public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string? ConnectionString { get; set; }

    public string InstanceName { get; set; } = "pms:";

    /// <summary>Default lifetime for cached template/configuration payloads.</summary>
    public TimeSpan DefaultTtl { get; set; } = TimeSpan.FromMinutes(10);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ConnectionString);
}
