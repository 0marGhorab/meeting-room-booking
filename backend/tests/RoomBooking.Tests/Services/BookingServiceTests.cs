using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Infrastructure.Locking;
using RoomBooking.Api.Models;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Services;

public class BookingServiceTests : IDisposable
{
    private static readonly DateTime Day = new(2026, 12, 14);
    private readonly SqliteTestDatabase _database = new();
    private readonly FakeClock _clock = new(Day.AddHours(7));
    private readonly CountingRoomLockProvider _lockProvider = new();

    public void Dispose() => _database.Dispose();

    // ---- Creating a booking -------------------------------------------------------------------

    [Fact]
    public async Task ValidRequest_SavesBooking_AndReturnsIt()
    {
        await using var context = _database.CreateContext();

        var response = await CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None);

        Assert.True(response.Id > 0);
        Assert.Equal(new BookingResponse(response.Id, 1, "Sprint planning", "test.user@example.com", At("10:00"), At("11:00"), _clock.OfficeNow), response);

        await using var readContext = _database.CreateContext();
        var saved = await readContext.Bookings.SingleAsync();
        Assert.Equal(response.Id, saved.Id);
        Assert.Equal(At("10:00"), saved.StartTime);
    }

    [Fact]
    public async Task CreatedAt_IsSetFromTheClock()
    {
        _clock.OfficeNow = Day.AddHours(7).AddMinutes(42);
        await using var context = _database.CreateContext();

        var response = await CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None);

        Assert.Equal(Day.AddHours(7).AddMinutes(42), response.CreatedAt);
    }

    // ---- Rule 1: overlap ----------------------------------------------------------------------

    // New bookings are one-hour slots, but the overlap check stays general: rows already in the
    // database (or added outside the API) can have any length, so seeded bookings vary here.

    [Theory]
    [InlineData("09:00", "10:00")] // ends exactly when the existing one starts
    [InlineData("11:00", "12:00")] // starts exactly when the existing one ends
    [InlineData("08:00", "09:00")] // entirely before
    [InlineData("12:00", "13:00")] // entirely after
    public async Task NonOverlappingSlot_IsAllowed(string start, string end)
    {
        await SeedBookingAsync(roomId: 1, "10:00", "11:00");
        await using var context = _database.CreateContext();

        await CreateService(context).CreateAsync(Request(1, start, end), CancellationToken.None);

        Assert.Equal(2, await context.Bookings.CountAsync());
    }

    [Theory]
    [InlineData("10:00", "11:00")] // identical times
    [InlineData("10:30", "11:30")] // new slot overlaps the start of the existing booking
    [InlineData("09:30", "10:30")] // new slot overlaps the end of the existing booking
    [InlineData("10:15", "10:45")] // new slot contains the existing booking
    [InlineData("09:00", "12:00")] // new slot is inside the existing booking
    [InlineData("10:59", "11:30")] // overlaps by one minute
    public async Task OverlappingSlot_IsRejectedWithConflict(string existingStart, string existingEnd)
    {
        await SeedBookingAsync(roomId: 1, existingStart, existingEnd);
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None));

        Assert.Equal(BookingService.OverlapMessage, exception.Message);
        Assert.Equal(1, await context.Bookings.CountAsync());
    }

    [Fact]
    public async Task SameSlot_InADifferentRoom_IsAllowed()
    {
        await SeedBookingAsync(roomId: 1, "10:00", "11:00");
        await using var context = _database.CreateContext();

        var response = await CreateService(context).CreateAsync(Request(2, "10:00", "11:00"), CancellationToken.None);

        Assert.Equal(2, response.RoomId);
    }

    [Fact]
    public async Task SameTimes_OnAnotherDay_AreAllowed()
    {
        await SeedBookingAsync(roomId: 1, "10:00", "11:00");
        await using var context = _database.CreateContext();
        var nextDay = Request(1, "10:00", "11:00") with { StartTime = At("10:00").AddDays(1), EndTime = At("11:00").AddDays(1) };

        await CreateService(context).CreateAsync(nextDay, CancellationToken.None);

        Assert.Equal(2, await context.Bookings.CountAsync());
    }

    // ---- Check order ----------------------------------------------------------------------------

    [Fact]
    public async Task UnknownRoom_ThrowsNotFound_WithoutTakingTheLock()
    {
        await using var context = _database.CreateContext();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => CreateService(context).CreateAsync(Request(99, "10:00", "11:00"), CancellationToken.None));

        Assert.Equal("Room 99 was not found.", exception.Message);
        Assert.Equal(0, _lockProvider.GetLockCalls);
    }

    [Fact]
    public async Task InvalidRequest_NeverReachesTheDatabaseOrTheLock()
    {
        // A disposed context throws on any database access, so reaching the database would fail this test.
        var disposedContext = _database.CreateContext();
        await disposedContext.DisposeAsync();

        await Assert.ThrowsAsync<ValidationException>(
            () => CreateService(disposedContext).CreateAsync(new CreateBookingRequest(), CancellationToken.None));

        Assert.Equal(0, _lockProvider.GetLockCalls);
    }

    [Fact]
    public async Task ValidationErrors_AreReportedBeforeAnUnknownRoom()
    {
        await using var context = _database.CreateContext();

        await Assert.ThrowsAsync<ValidationException>(
            () => CreateService(context).CreateAsync(Request(99, "11:00", "10:00"), CancellationToken.None));
    }

    // ---- Locking --------------------------------------------------------------------------------

    [Fact]
    public async Task LockIsReleased_AfterAConflict_SoTheNextBookingStillWorks()
    {
        await SeedBookingAsync(roomId: 1, "10:00", "11:00");
        await using var context = _database.CreateContext();
        var service = CreateService(context);

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None));
        await service.CreateAsync(Request(1, "11:00", "12:00"), CancellationToken.None);

        Assert.Equal(1, _lockProvider.GetLock(1).CurrentCount);
    }

    [Fact]
    public async Task LockIsReleased_AfterADatabaseFailure()
    {
        // The context is disposed after the room check runs, so the overlap query inside the lock throws.
        var context = _database.CreateContext();
        var service = CreateService(context, new DisposeContextOnLockProvider(_lockProvider, context));

        await Assert.ThrowsAsync<ObjectDisposedException>(() => service.CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None));

        Assert.Equal(1, _lockProvider.GetLock(1).CurrentCount);
    }

    [Fact]
    public async Task BookingInOneRoom_DoesNotWaitForAnotherRoomsLock()
    {
        var room1Lock = _lockProvider.GetLock(1);
        await room1Lock.WaitAsync();
        try
        {
            await using var context = _database.CreateContext();
            var room2Booking = CreateService(context).CreateAsync(Request(2, "10:00", "11:00"), CancellationToken.None);

            var finished = await Task.WhenAny(room2Booking, Task.Delay(TimeSpan.FromSeconds(5)));

            Assert.Same(room2Booking, finished);
            await room2Booking;
        }
        finally
        {
            room1Lock.Release();
        }
    }

    [Fact]
    public async Task BookingInARoom_WaitsWhileThatRoomIsLocked()
    {
        var room1Lock = _lockProvider.GetLock(1);
        await room1Lock.WaitAsync();
        await using var context = _database.CreateContext();

        var room1Booking = CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None);
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        Assert.False(room1Booking.IsCompleted);

        room1Lock.Release();
        await room1Booking;
    }

    [Fact]
    public async Task RequestCancelledWhileWaitingForTheLock_DoesNotReleaseALockItNeverHeld()
    {
        var room1Lock = _lockProvider.GetLock(1);
        await room1Lock.WaitAsync();
        await using var context = _database.CreateContext();
        using var cancellation = new CancellationTokenSource();

        var waitingBooking = CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waitingBooking);
        Assert.Equal(0, room1Lock.CurrentCount); // still held by the test, not released by the cancelled request
        room1Lock.Release();
        Assert.Equal(1, room1Lock.CurrentCount);
        Assert.Equal(0, await context.Bookings.CountAsync());
    }

    [Fact]
    public async Task ConcurrentRequests_ForTheSameSlot_OnlyOneSucceeds()
    {
        const int requestCount = 10;
        using var database = new SqliteFileTestDatabase();
        var sharedLockProvider = new RoomLockProvider(); // one per app, as registered in DI
        using var startSignal = new ManualResetEventSlim(false);

        // Each request gets its own DbContext and connection, as separate HTTP requests do.
        var requests = Enumerable.Range(0, requestCount).Select(_ => Task.Run(async () =>
        {
            await using var context = database.CreateContext();
            var service = new BookingService(context, new BookingValidator(_clock), sharedLockProvider, new PinAttemptLimiter(_clock), _clock);
            startSignal.Wait();
            try
            {
                await service.CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None);
                return "created";
            }
            catch (ConflictException)
            {
                return "conflict";
            }
        })).ToList();

        startSignal.Set();
        var outcomes = await Task.WhenAll(requests);

        Assert.Equal(1, outcomes.Count(o => o == "created"));
        Assert.Equal(requestCount - 1, outcomes.Count(o => o == "conflict"));
        await using var readContext = database.CreateContext();
        Assert.Equal(1, await readContext.Bookings.CountAsync());
    }

    // ---- PIN ----------------------------------------------------------------------------------------

    [Fact]
    public async Task Create_StoresOnlyASaltedHashOfThePin_AndNeverReturnsIt()
    {
        await using var context = _database.CreateContext();

        var response = await CreateService(context).CreateAsync(Request(1, "10:00", "11:00"), CancellationToken.None);

        var stored = await context.Bookings.AsNoTracking().SingleAsync();
        Assert.NotNull(stored.PinHash);
        Assert.DoesNotContain("1234", stored.PinHash);
        Assert.True(BookingPin.Verify("1234", stored.PinHash));
        Assert.DoesNotContain(typeof(BookingResponse).GetProperties(), p => p.Name.Contains("Pin"));
        Assert.Equal(stored.Id, response.Id);
    }

    // ---- Helpers ----------------------------------------------------------------------------------

    private BookingService CreateService(AppDbContext context, IRoomLockProvider? lockProvider = null) =>
        new(context, new BookingValidator(_clock), lockProvider ?? _lockProvider, new PinAttemptLimiter(_clock), _clock);

    private static DateTime At(string time) => Day.Add(TimeSpan.Parse(time));

    private static CreateBookingRequest Request(int roomId, string start, string end) => new()
    {
        RoomId = roomId,
        Title = "Sprint planning",
        BookedBy = "test.user@example.com",
        StartTime = At(start),
        EndTime = At(end),
        Pin = "1234",
    };

    private async Task SeedBookingAsync(int roomId, string start, string end)
    {
        await using var context = _database.CreateContext();
        context.Bookings.Add(new Booking
        {
            RoomId = roomId,
            Title = "Existing meeting",
            BookedBy = "someone@example.com",
            StartTime = At(start),
            EndTime = At(end),
            CreatedAt = Day,
        });
        await context.SaveChangesAsync();
    }

    /// <summary>Disposes the context at the moment the lock is requested, to simulate a database failure inside the lock.</summary>
    private sealed class DisposeContextOnLockProvider(IRoomLockProvider inner, AppDbContext context) : IRoomLockProvider
    {
        public SemaphoreSlim GetLock(int roomId)
        {
            context.Dispose();
            return inner.GetLock(roomId);
        }
    }
}
