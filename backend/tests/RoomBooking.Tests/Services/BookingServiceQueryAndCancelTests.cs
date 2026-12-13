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
    private const string Pin = "1234";
    private PinAttemptLimiter? _pinAttempts;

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

        await CreateService(context).CancelAsync(id, Pin, CancellationToken.None);

        await using var readContext = _database.CreateContext();
        Assert.Equal([other], await readContext.Bookings.Select(b => b.Id).ToListAsync());
    }

    [Fact]
    public async Task Cancel_UnknownBooking_ThrowsNotFound()
    {
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context).CancelAsync(404, Pin, CancellationToken.None));

        Assert.Equal("Booking 404 was not found.", exception.Message);
    }

    [Fact]
    public async Task Cancel_Twice_SecondTimeThrowsNotFound()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        await service.CancelAsync(id, Pin, CancellationToken.None);

        await Assert.ThrowsAsync<NotFoundException>(() => service.CancelAsync(id, Pin, CancellationToken.None));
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
            StartTime = Day.AddHours(9), EndTime = Day.AddHours(10), Pin = "5678",
        };

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(sameSlot, CancellationToken.None));
        await service.CancelAsync(id, Pin, CancellationToken.None);
        var rebooked = await service.CreateAsync(sameSlot, CancellationToken.None);

        Assert.Equal("Retro", rebooked.Title);
    }

    // ---- Cancel: PIN ----------------------------------------------------------------------------

    [Fact]
    public async Task Cancel_WithWrongPin_IsForbidden_AndKeepsTheBooking()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService(context).CancelAsync(id, "4321", CancellationToken.None));

        Assert.Equal(BookingErrors.WrongPin, exception.Message);
        Assert.Equal(1, await context.Bookings.CountAsync());
    }

    [Theory]
    [InlineData(null, "PIN is required.")]
    [InlineData("", "PIN is required.")]
    [InlineData("123", "PIN must be exactly 4 digits.")]
    [InlineData("12345", "PIN must be exactly 4 digits.")]
    [InlineData("12a4", "PIN must be exactly 4 digits.")]
    [InlineData(" 1234", "PIN must be exactly 4 digits.")]
    [InlineData("١٢٣٤", "PIN must be exactly 4 digits.")] // Arabic-Indic digits are not accepted
    public async Task Cancel_WithMissingOrMalformedPin_IsAValidationError(string? pin, string message)
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => CreateService(context).CancelAsync(id, pin, CancellationToken.None));

        Assert.Equal([message], exception.Errors[BookingErrors.PinField]);
    }

    [Fact]
    public async Task Cancel_UnknownBooking_IsNotFound_EvenWithoutAPin()
    {
        await using var context = _database.CreateContext();

        await Assert.ThrowsAsync<NotFoundException>(() => CreateService(context).CancelAsync(404, null, CancellationToken.None));
    }

    [Fact]
    public async Task Cancel_BookingMadeBeforePins_IsForbidden()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10), pin: null);
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<ForbiddenException>(
            () => CreateService(context).CancelAsync(id, Pin, CancellationToken.None));

        Assert.Equal(BookingErrors.NoPin, exception.Message);
    }

    [Fact]
    public async Task Cancel_AfterFiveWrongPins_IsLocked_EvenWithTheRightPin_Until15MinutesPass()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        for (var i = 0; i < PinAttemptLimiter.MaxFailures; i++)
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => service.CancelAsync(id, "0000", CancellationToken.None));
        }

        var locked = await Assert.ThrowsAsync<TooManyAttemptsException>(() => service.CancelAsync(id, Pin, CancellationToken.None));
        Assert.Equal("Too many wrong PINs. Try again in 15 minutes.", locked.Message);

        _clock.OfficeNow = _clock.OfficeNow.AddMinutes(15);
        await service.CancelAsync(id, Pin, CancellationToken.None);
        Assert.Equal(0, await context.Bookings.CountAsync());
    }

    [Fact]
    public async Task WrongPinsForOneBooking_DoNotLockAnother()
    {
        var guessed = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        var other = await SeedAsync(roomId: 1, Day.AddHours(11), Day.AddHours(12));
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        for (var i = 0; i < PinAttemptLimiter.MaxFailures; i++)
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => service.CancelAsync(guessed, "0000", CancellationToken.None));
        }

        await service.CancelAsync(other, Pin, CancellationToken.None);
    }

    [Fact]
    public async Task FewerThanFiveWrongPins_ThenTheRightOne_Cancels()
    {
        var id = await SeedAsync(roomId: 1, Day.AddHours(9), Day.AddHours(10));
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        for (var i = 0; i < PinAttemptLimiter.MaxFailures - 1; i++)
        {
            await Assert.ThrowsAsync<ForbiddenException>(() => service.CancelAsync(id, "0000", CancellationToken.None));
        }

        await service.CancelAsync(id, Pin, CancellationToken.None);
        Assert.Equal(0, await context.Bookings.CountAsync());
    }

    // ---- Helpers ------------------------------------------------------------------------------------

    // One limiter per test, shared by every service it creates (like the singleton in the API).
    private BookingService CreateService(Api.Data.AppDbContext context) =>
        new(context, new BookingValidator(_clock), new RoomLockProvider(), _pinAttempts ??= new PinAttemptLimiter(_clock), _clock);

    private async Task<IReadOnlyList<BookingResponse>> GetScheduleAsync(int roomId, DateOnly date)
    {
        await using var context = _database.CreateContext();
        return await CreateService(context).GetForRoomAndDayAsync(roomId, date, CancellationToken.None);
    }

    private async Task<int> SeedAsync(int roomId, DateTime start, DateTime end, string? pin = Pin)
    {
        await using var context = _database.CreateContext();
        var booking = new Booking
        {
            RoomId = roomId, Title = "Meeting", BookedBy = "someone@example.com",
            StartTime = start, EndTime = end, CreatedAt = Day,
            PinHash = pin is null ? null : BookingPin.Hash(pin),
        };
        context.Bookings.Add(booking);
        await context.SaveChangesAsync();
        return booking.Id;
    }
}
