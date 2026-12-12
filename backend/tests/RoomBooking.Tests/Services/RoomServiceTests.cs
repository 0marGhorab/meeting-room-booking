using RoomBooking.Api.Data;
using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Models;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Services;

public class RoomServiceTests : IDisposable
{
    // Seeded rooms by capacity: Luxor(3)=4, Aswan(4)=6, Nile(1)=8, Pyramids(2)=12, Alexandria Boardroom(5)=20.
    private static readonly DateOnly Day = new(2026, 12, 14);
    private readonly SqliteTestDatabase _database = new();
    private readonly FakeClock _clock = new(Day.ToDateTime(new TimeOnly(7, 0)));

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task GetAll_ReturnsSeededRooms_OrderedById()
    {
        await using var context = _database.CreateContext();

        var rooms = await CreateService(context).GetAllAsync(CancellationToken.None);

        Assert.Equal(RoomSeedData.Rooms.Select(r => r.Id), rooms.Select(r => r.Id));
        Assert.Equal("Nile", rooms[0].Name);
        Assert.Equal(8, rooms[0].Capacity);
        Assert.Equal(1, rooms[0].Floor);
    }

    [Fact]
    public async Task FindAvailable_ReturnsRoomsThatFit_SmallestFirst()
    {
        var rooms = await FindAsync("09:00", "10:00", attendees: 5);

        Assert.Equal([4, 1, 2, 5], rooms.Select(r => r.Id));
    }

    [Fact]
    public async Task FindAvailable_RoomWithExactlyEnoughSeats_Fits()
    {
        var rooms = await FindAsync("09:00", "10:00", attendees: 4);

        Assert.Equal(3, rooms[0].Id);
    }

    [Fact]
    public async Task FindAvailable_LeavesOutRoomsWithAnOverlappingBooking()
    {
        await AddBookingAsync(roomId: 4, "09:00", "10:00");

        var rooms = await FindAsync("09:30", "10:30", attendees: 5);

        Assert.Equal([1, 2, 5], rooms.Select(r => r.Id));
    }

    [Fact]
    public async Task FindAvailable_BackToBackBookings_DoNotBlockTheRoom()
    {
        await AddBookingAsync(roomId: 4, "09:00", "10:00");
        await AddBookingAsync(roomId: 4, "11:00", "12:00");

        var rooms = await FindAsync("10:00", "11:00", attendees: 5);

        Assert.Equal(4, rooms[0].Id);
    }

    [Fact]
    public async Task FindAvailable_BookingOnAnotherDay_DoesNotBlockTheRoom()
    {
        await AddBookingAsync(roomId: 4, "09:00", "10:00", Day.AddDays(1));

        var rooms = await FindAsync("09:00", "10:00", attendees: 5);

        Assert.Equal(4, rooms[0].Id);
    }

    [Fact]
    public async Task FindAvailable_NoRoomBigEnough_ReturnsEmpty()
    {
        Assert.Empty(await FindAsync("09:00", "10:00", attendees: 21));
    }

    [Fact]
    public async Task FindAvailable_AllFittingRoomsBusy_ReturnsEmpty()
    {
        await AddBookingAsync(roomId: 5, "09:00", "11:00");

        Assert.Empty(await FindAsync("10:00", "10:30", attendees: 15));
    }

    [Fact]
    public async Task FindAvailable_SlotBreakingTheBookingRules_ThrowsWithEveryError()
    {
        _clock.OfficeNow = Day.ToDateTime(new TimeOnly(12, 0));

        var exception = await Assert.ThrowsAsync<ValidationException>(() => FindAsync("11:00", "16:00", attendees: 2));

        Assert.Equal([BookingErrors.StartInPast], exception.Errors[BookingErrors.StartTimeField]);
        Assert.Equal([BookingErrors.TooLong], exception.Errors[BookingErrors.EndTimeField]);
    }

    [Fact]
    public async Task FindAvailable_EndNotAfterStart_Throws()
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(() => FindAsync("10:00", "09:00", attendees: 2));

        Assert.Equal([BookingErrors.EndNotAfterStart], exception.Errors[BookingErrors.EndTimeField]);
    }

    private RoomService CreateService(AppDbContext context) => new(context, new BookingValidator(_clock));

    private async Task<IReadOnlyList<RoomResponse>> FindAsync(string start, string end, int attendees)
    {
        await using var context = _database.CreateContext();
        return await CreateService(context).FindAvailableAsync(
            Day, TimeOnly.Parse(start), TimeOnly.Parse(end), attendees, CancellationToken.None);
    }

    private async Task AddBookingAsync(int roomId, string start, string end, DateOnly? day = null)
    {
        var date = day ?? Day;
        await using var context = _database.CreateContext();
        context.Bookings.Add(new Booking
        {
            RoomId = roomId,
            Title = "Existing",
            BookedBy = "test.user@example.com",
            StartTime = date.ToDateTime(TimeOnly.Parse(start)),
            EndTime = date.ToDateTime(TimeOnly.Parse(end)),
            CreatedAt = _clock.OfficeNow,
        });
        await context.SaveChangesAsync();
    }
}
