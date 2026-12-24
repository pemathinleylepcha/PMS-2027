using Microsoft.EntityFrameworkCore;
using PMS.Domain.Forms;
using PMS.Domain.Identity;

namespace PMS.Infrastructure.Persistence;

/// <summary>
/// EF Core unit of work for the PMS platform. Entity configurations are discovered from this assembly,
/// so each aggregate keeps its mapping in its own <c>IEntityTypeConfiguration</c>.
/// </summary>
public sealed class PmsDbContext(DbContextOptions<PmsDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<LoginLinkToken> LoginLinkTokens => Set<LoginLinkToken>();

    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    public DbSet<FormTemplate> FormTemplates => Set<FormTemplate>();

    public DbSet<FormSubmission> FormSubmissions => Set<FormSubmission>();

    public DbSet<FormUpload> FormUploads => Set<FormUpload>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PmsDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
