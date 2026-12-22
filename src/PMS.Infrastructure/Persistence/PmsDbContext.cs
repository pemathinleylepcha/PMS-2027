using Microsoft.EntityFrameworkCore;

namespace PMS.Infrastructure.Persistence;

/// <summary>
/// EF Core unit of work for the PMS platform. Entity configurations are discovered from this assembly,
/// so each aggregate keeps its mapping in its own <c>IEntityTypeConfiguration</c>.
/// </summary>
public sealed class PmsDbContext(DbContextOptions<PmsDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PmsDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
