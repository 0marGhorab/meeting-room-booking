using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Infrastructure.Locking;
using RoomBooking.Api.Models;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Services;

/// <summary>Reading a room's schedule, getting one booking, and cancelling.</summary>
public class BookingServiceQueryAndCancelTests : IDisposable
{
    private static readonly DateTime Day = new(2026, 12, 14);
    private static readonly DateOnly DayDate = DateOnly.FromDateTime(Day);
    private readonly SqliteTestDatabase _database = new();
    private readonly FakeClock _clock = new(Day.AddHours(7));

    public void Dispose() => _database.Dispose();

    // ---- Room schedule for a day ----------------------------------------------------------------

    [Fact]
    public async Task Schedule_ReturnsOnlyThatRoomAndDay_OrderedByStartTime()
    {
        var afternoon = await SeedAsync(roomId: 1, Day.AddHours(15), Day.AddHours(16));
        var morning = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        var midday = await SeedAsync(roomId: 1, Day.AddHours(12), Day.AddHours(13));
        await SeedAsync(roomId: 2, Day.AddHours(9), Day.AddHours(10)); // other room

        var schedule = await GetScheduleAsync(roomId: 1, DayDate);

        Assert.Equal([morning, midday, afternoon], schedule.Select(b => b.Id));
    }

    [Fact]
    public async Task Schedule_ExcludesBookingsOnAdjacentDays()
    {
        await SeedAsync(roomId: 1, Day.AddDays(-1).AddHours(19), Day.AddDays(-1).AddHours(20)); // previous evening
        var firstOfDay = await SeedAsync(roomId: 1, Day.AddHours(8), Day.AddHours(9));
        var lastOfDay = await SeedAsync(roomId: 1, Day.AddHours(19), Day.AddHours(20));
        await SeedAsync(roomId: 1, Day.AddDays(1).AddHours(8), Day.AddDays(1).AddHours(9)); // next morning

        var schedule = await GetScheduleAsync(roomId: 1, DayDate);

        Assert.Equal([firstOfDay, lastOfDay], schedule.Select(b => b.Id));
    }

    [Fact]
    public async Task Schedule_ForADayWithoutBookings_IsEmpty()
    {
        Assert.Empty(await GetScheduleAsync(roomId: 1, DayDate));
    }

    [Fact]
    public async Task Schedule_ForUnknownRoom_ThrowsNotFound()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => GetScheduleAsync(roomId: 99, DayDate));

        Assert.Equal("Room 99 was not found.", exception.Message);
    }

    // ---- Get one booking --------------------------------------------------------------------------

    [Fact]
    public async Task GetById_ReturnsTheBooking()
    {
        var id = await SeedAsync(roomId: 3, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();

        var booking = await CreateService(context).GetByIdAsync(id, CancellationToken.None);

        Assert.Equal(id, booking.Id);
        Assert.Equal(3, booking.RoomId);
        Assert.Equal(Day.AddHours(9), booking.StartTime);
    }

    [Fact]
    public async Task GetById_ForUnknownBooking_ThrowsNotFound()
    {
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context).GetByIdAsync(404, CancellationToken.None));

        Assert.Equal("Booking 404 was not found.", exception.Message);
    }

    // ---- Cancel -----------------------------------------------------------------------------------

    [Fact]
    public async Task Cancel_RemovesTheBooking()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        var other = await SeedAsync(roomId: 1, Day.AddHours(11), Day.AddHours(12));
        await using var context = _database.CreateContext();

        await CreateService(context).CancelAsync(id, CancellationToken.None);

        await using var readContext = _database.CreateContext();
        Assert.Equal([other], await readContext.Bookings.Select(b => b.Id).ToListAsync());
    }

    [Fact]
    public async Task Cancel_UnknownBooking_ThrowsNotFound()
    {
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context).CancelAsync(404, CancellationToken.None));

        Assert.Equal("Booking 404 was not found.", exception.Message);
    }

    [Fact]
    public async Task Cancel_Twice_SecondTimeThrowsNotFound()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        await service.CancelAsync(id, CancellationToken.None);

        await Assert.ThrowsAsync<NotFoundException>(() => service.CancelAsync(id, CancellationToken.None));
    }

    [Fact]
    public async Task CancelledSlot_CanBeBookedAgain()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();
        var service = CreateService(context);
        var sameSlot = new CreateBookingRequest
        {
            RoomId = 1, Title = "Retro", BookedBy = "test.user@example.com",
            StartTime = Day.AddHours(9), EndTime = Day.AddHours(10),
        };

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(sameSlot, CancellationToken.None));
        await service.CancelAsync(id, CancellationToken.None);
        var rebooked = await service.CreateAsync(sameSlot, CancellationToken.None);

        Assert.Equal("Retro", rebooked.Title);
    }

    // ---- Helpers ------------------------------------------------------------------------------------

    private BookingService CreateService(Api.Data.AppDbContext context) =>
        new(context, new BookingValidator(_clock), new RoomLockProvider(), _clock);

    private async Task<IReadOnlyList<BookingResponse>> GetScheduleAsync(int roomId, DateOnly date)
    {
        await using var context = _database.CreateContext();
        return await CreateService(context).GetForRoomAndDayAsync(roomId, date, CancellationToken.None);
    }

    private async Task<int> SeedAsync(int roomId, DateTime start, DateTime end)
    {
        await using var context = _database.CreateContext();
        var booking = new Booking
        {
            RoomId = roomId, Title = "Meeting", BookedBy = "someone@example.com",
            StartTime = start, EndTime = end, CreatedAt = Day,
        };
        context.Bookings.Add(booking);
        await context.SaveChangesAsync();
        return booking.Id;
    }
}
