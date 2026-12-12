using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;

namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>
/// A real SQLite database held in memory for the lifetime of this object. Unlike the EF InMemory
/// provider, it enforces foreign keys and translates queries the same way production does.
/// The schema is created and seeded on construction.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteTestDatabase()
    {
        // The in-memory database lives as long as this connection stays open.
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    /// <summary>Returns a new context (with an empty change tracker) on the shared database.</summary>
    public AppDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}
