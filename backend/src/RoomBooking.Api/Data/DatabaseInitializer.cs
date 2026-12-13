using Microsoft.EntityFrameworkCore;

namespace RoomBooking.Api.Data;

public static class DatabaseInitializer
{
    /// <summary>
    /// Creates the SQLite database and seeds the rooms if the database does not exist yet,
    /// so the API runs on a clean machine with no setup.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        await AddPinColumnIfMissingAsync(dbContext);
    }

    /// <summary>
    /// <c>EnsureCreated</c> never changes an existing database, so a database made before booking PINs
    /// gets the column here. Its old bookings keep a null PIN (they cannot be cancelled through the API).
    /// </summary>
    private static async Task AddPinColumnIfMissingAsync(AppDbContext dbContext)
    {
        var columns = await dbContext.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Bookings')")
            .ToListAsync();

        if (!columns.Contains("PinHash"))
        {
            await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE Bookings ADD COLUMN PinHash TEXT NULL");
        }
    }
}
