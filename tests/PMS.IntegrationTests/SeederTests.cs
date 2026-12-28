using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PMS.Application.Common;
using PMS.Application.Forms;
using PMS.Application.Seeding;
using PMS.Infrastructure.Forms;
using PMS.Infrastructure.Identity;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Seeding;

namespace PMS.IntegrationTests;

/// <summary>
/// Covers both seeding paths. The SQL seeder runs against SQLite so the EF mapping, the unique index on
/// the normalised email and the idempotency check are all exercised on a real relational provider.
/// </summary>
public sealed class SeederTests
{
    /// <summary>
    /// A form service over the in-memory stores, so the seeder's form step runs without a database.
    /// </summary>
    private static FormService CreateFormService()
    {
        var options = Options.Create(new FormStoreOptions
        {
            UploadDirectory = Path.Combine(Path.GetTempPath(), "pms-seeder-tests", Guid.NewGuid().ToString("N"))
        });

        return new FormService(
            new InMemoryFormTemplateStore(),
            new InMemoryFormSubmissionStore(),
            new InMemoryFormUploadStore(),
            new LocalFormFileStorage(options),
            options,
            new SystemClock());
    }

    [Fact]
    public async Task In_memory_seeder_creates_one_account_per_role()
    {
        var users = new InMemoryUserStore();
        var seeder = new InMemoryDataSeeder(users, CreateFormService(), new SystemClock());

        var result = await seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(SeedData.Users.Count, result.UsersCreated);
        Assert.Equal(0, result.UsersSkipped);
        Assert.True(result.ChangedAnything);

        foreach (var seed in SeedData.Users)
        {
            var user = await users.FindByNormalizedEmailAsync(SeedData.Normalize(seed.Email), CancellationToken.None);

            Assert.NotNull(user);
            Assert.Equal(seed.DisplayName, user.DisplayName);
            Assert.Equal(seed.Roles, user.Roles);
            Assert.True(user.IsActive);
            Assert.Equal(SeedConstants.CreatedBy, user.CreatedBy);
        }
    }

    [Fact]
    public async Task In_memory_seeder_is_idempotent()
    {
        var users = new InMemoryUserStore();
        var seeder = new InMemoryDataSeeder(users, CreateFormService(), new SystemClock());

        await seeder.SeedAsync(CancellationToken.None);
        var second = await seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(0, second.UsersCreated);
        Assert.Equal(SeedData.Users.Count, second.UsersSkipped);
        Assert.False(second.ChangedAnything);
    }

    [Fact]
    public async Task In_memory_seeder_creates_every_seeded_form()
    {
        var forms = CreateFormService();
        var seeder = new InMemoryDataSeeder(new InMemoryUserStore(), forms, new SystemClock());

        var result = await seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(SeedForms.All.Count, result.FormsCreated);
        Assert.Equal(19, result.FormsCreated);
        Assert.Equal(0, result.FormsSkipped);

        var templates = await forms.ListTemplatesAsync(includeUnpublished: true, CancellationToken.None);

        Assert.Equal(19, templates.Count);
        Assert.All(templates, template => Assert.Equal("Published", template.Status));
        Assert.Contains(templates, template => template.Key == "appraisal-teaching-only");
        Assert.Contains(templates, template => template.Key == "cap005");
    }

    [Fact]
    public async Task In_memory_seeder_does_not_duplicate_forms_on_a_second_run()
    {
        var forms = CreateFormService();
        var seeder = new InMemoryDataSeeder(new InMemoryUserStore(), forms, new SystemClock());

        await seeder.SeedAsync(CancellationToken.None);
        var second = await seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(0, second.FormsCreated);
        Assert.Equal(19, second.FormsSkipped);

        var templates = await forms.ListTemplatesAsync(includeUnpublished: true, CancellationToken.None);

        Assert.Equal(19, templates.Count);
    }

    [Fact]
    public async Task Sql_seeder_creates_one_account_per_role()
    {
        await using var fixture = await SqlFixture.CreateAsync();

        var result = await fixture.Seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(SeedData.Users.Count, result.UsersCreated);
        Assert.Equal(0, result.UsersSkipped);

        var stored = await fixture.Db.Users.AsNoTracking().OrderBy(user => user.Email).ToListAsync();

        Assert.Equal(SeedData.Users.Count, stored.Count);

        foreach (var seed in SeedData.Users)
        {
            var user = Assert.Single(stored, candidate => candidate.Email == seed.Email);

            Assert.Equal(SeedData.Normalize(seed.Email), user.NormalizedEmail);
            Assert.Equal(seed.DisplayName, user.DisplayName);
            Assert.Equal(seed.Roles, user.Roles);
            Assert.True(user.IsActive);
            Assert.Equal(SeedConstants.CreatedBy, user.CreatedBy);
        }
    }

    [Fact]
    public async Task Sql_seeder_is_idempotent()
    {
        await using var fixture = await SqlFixture.CreateAsync();

        await fixture.Seeder.SeedAsync(CancellationToken.None);
        var second = await fixture.Seeder.SeedAsync(CancellationToken.None);

        Assert.Equal(0, second.UsersCreated);
        Assert.Equal(SeedData.Users.Count, second.UsersSkipped);

        var count = await fixture.Db.Users.AsNoTracking().CountAsync();

        Assert.Equal(SeedData.Users.Count, count);
    }

    [Fact]
    public async Task Sql_seeder_rejects_a_duplicate_normalised_email()
    {
        await using var fixture = await SqlFixture.CreateAsync();

        await fixture.Seeder.SeedAsync(CancellationToken.None);

        // The unique index is what stops two accounts sharing an address, not the seeder's own check.
        fixture.Db.Users.Add(new PMS.Domain.Identity.User
        {
            Email = "FACULTY@pms.local",
            NormalizedEmail = SeedData.Normalize("faculty@pms.local"),
            DisplayName = "Duplicate",
            IsActive = true
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Db.SaveChangesAsync());
    }

    /// <summary>A throwaway SQLite database held open for the lifetime of a test.</summary>
    private sealed class SqlFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        private SqlFixture(SqliteConnection connection, PmsDbContext db)
        {
            _connection = connection;
            Db = db;
            Seeder = new SqlDataSeeder(db, CreateFormService(), new SystemClock());
        }

        public PmsDbContext Db { get; }

        public SqlDataSeeder Seeder { get; }

        public static async Task<SqlFixture> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<PmsDbContext>()
                .UseSqlite(connection)
                .Options;

            var db = new PmsDbContext(options);
            await db.Database.EnsureCreatedAsync();

            return new SqlFixture(connection, db);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
