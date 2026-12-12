using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RoomBooking.Api.Data;
using RoomBooking.Api.Infrastructure.Time;

namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>
/// Runs the real API in memory (same Program.cs, middleware, DI and JSON settings) with two test
/// replacements: a throwaway SQLite file database, and a <see cref="FakeClock"/> so "now" is fixed.
/// </summary>
public sealed class RoomBookingApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Early morning on <see cref="Day"/>, so every slot of that day is bookable.</summary>
    public static readonly DateTime Day = new(2026, 12, 14);

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"roombooking-api-test-{Guid.NewGuid():N}.db");

    public FakeClock Clock { get; } = new(Day.AddHours(7));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={_databasePath}"));

            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_databasePath);
        }
    }
}
