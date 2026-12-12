using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Models;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Data;

public class AppDbContextTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Seed_CreatesTheExpectedRooms()
    {
        await using var context = _database.CreateContext();

        var rooms = await context.Rooms.OrderBy(r => r.Id).ToListAsync();

        Assert.Equal(RoomSeedData.Rooms.Count, rooms.Count);
        Assert.All(RoomSeedData.Rooms.Zip(rooms), pair =>
        {
            var (expected, actual) = pair;
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Capacity, actual.Capacity);
            Assert.Equal(expected.Floor, actual.Floor);
        });
    }

    [Fact]
    public async Task InsertBooking_WithNonExistentRoom_IsRejectedByForeignKey()
    {
        await using var context = _database.CreateContext();
        context.Bookings.Add(NewBooking(roomId: 999));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task InsertBooking_WithExistingRoom_IsSaved()
    {
        await using (var context = _database.CreateContext())
        {
            context.Bookings.Add(NewBooking(roomId: 1));
            await context.SaveChangesAsync();
        }

        await using var readContext = _database.CreateContext();
        var saved = await readContext.Bookings.SingleAsync();
        Assert.Equal(1, saved.RoomId);
        Assert.Equal(new DateTime(2026, 12, 14, 10, 0, 0), saved.StartTime);
        Assert.Equal(DateTimeKind.Unspecified, saved.StartTime.Kind);
    }

    [Fact]
    public async Task DeleteRoom_ThatHasBookings_IsBlocked()
    {
        await using (var context = _database.CreateContext())
        {
            context.Bookings.Add(NewBooking(roomId: 1));
            await context.SaveChangesAsync();
        }

        // A fresh context does not track the booking, so the database itself must enforce the restriction.
        await using var deleteContext = _database.CreateContext();
        var room = await deleteContext.Rooms.SingleAsync(r => r.Id == 1);
        deleteContext.Rooms.Remove(room);

        await Assert.ThrowsAsync<DbUpdateException>(() => deleteContext.SaveChangesAsync());
    }

    private static Booking NewBooking(int roomId) => new()
    {
        RoomId = roomId,
        Title = "Sprint planning",
        BookedBy = "test.user@example.com",
        StartTime = new DateTime(2026, 12, 14, 10, 0, 0),
        EndTime = new DateTime(2026, 12, 14, 11, 0, 0),
        CreatedAt = new DateTime(2026, 12, 12, 9, 0, 0),
    };
}
