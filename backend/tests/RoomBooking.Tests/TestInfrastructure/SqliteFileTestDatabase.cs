using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;

namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>
/// A throwaway SQLite database file for tests that need several connections at once (concurrency).
/// Each context opens its own connection, as separate requests do in the running API.
/// The file is deleted on dispose.
/// </summary>
public sealed class SqliteFileTestDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"roombooking-test-{Guid.NewGuid():N}.db");
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteFileTestDatabase()
    {
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public AppDbContext CreateContext() => new(_options);

    public void Dispose()
    {
        // Pooled connections keep the file open on Windows; release them before deleting.
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}
