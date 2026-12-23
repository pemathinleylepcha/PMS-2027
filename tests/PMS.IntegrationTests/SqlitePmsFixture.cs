using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PMS.Infrastructure.Persistence;

namespace PMS.IntegrationTests;

/// <summary>
/// A throwaway SQLite database held open for the lifetime of a test. It exercises the real EF
/// mapping, indexes and constraints without needing a SQL Server instance.
/// </summary>
internal sealed class SqlitePmsFixture : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private SqlitePmsFixture(SqliteConnection connection, PmsDbContext db)
    {
        _connection = connection;
        Db = db;
    }

    public PmsDbContext Db { get; }

    public static async Task<SqlitePmsFixture> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<PmsDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new PmsDbContext(options);
        await db.Database.EnsureCreatedAsync();

        return new SqlitePmsFixture(connection, db);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
