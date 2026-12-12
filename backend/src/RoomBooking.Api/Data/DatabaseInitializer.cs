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
    }
}
