using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Infrastructure.Locking;
using RoomBooking.Api.Infrastructure.Time;
using RoomBooking.Api.Models;

namespace RoomBooking.Api.Services;

public sealed class BookingService(
    AppDbContext dbContext,
    BookingValidator validator,
    IRoomLockProvider roomLockProvider,
    PinAttemptLimiter pinAttempts,
    IClock clock) : IBookingService
{
    public const string OverlapMessage = "This room is already booked for the selected time.";

    public async Task<BookingResponse> GetByIdAsync(int bookingId, CancellationToken cancellationToken)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

        return booking?.ToResponse() ?? throw BookingNotFound(bookingId);
    }

    public async Task<IReadOnlyList<BookingResponse>> GetForRoomAndDayAsync(int roomId, DateOnly date, CancellationToken cancellationToken)
    {
        await EnsureRoomExistsAsync(roomId, cancellationToken);

        // A booking never crosses midnight, so "on this day" means "starts on this day". Comparing with
        // the end of the day (not the start of the next one) also works for DateOnly.MaxValue.
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = date.ToDateTime(TimeOnly.MaxValue);

        var bookings = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.RoomId == roomId && b.StartTime >= dayStart && b.StartTime <= dayEnd)
            .OrderBy(b => b.StartTime)
            .ToListAsync(cancellationToken);

        return bookings.Select(b => b.ToResponse()).ToList();
    }

    public async Task<BookingResponse> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        // Cheapest checks first: an invalid request never touches the database or the lock.
        var booking = validator.Validate(request);
        await EnsureRoomExistsAsync(booking.RoomId, cancellationToken);

        // The overlap check and the insert must not interleave with another request for the same room,
        // otherwise two requests can both see a free slot and both insert. Only this section is locked.
        var roomLock = roomLockProvider.GetLock(booking.RoomId);
        await roomLock.WaitAsync(cancellationToken);
        try
        {
            if (await OverlapsExistingBookingAsync(booking, cancellationToken))
            {
                throw new ConflictException(OverlapMessage);
            }

            var entity = new Booking
            {
                RoomId = booking.RoomId,
                Title = booking.Title,
                BookedBy = booking.BookedBy,
                StartTime = booking.StartTime,
                EndTime = booking.EndTime,
                CreatedAt = clock.OfficeNow,
                PinHash = BookingPin.Hash(booking.Pin),
            };

            dbContext.Bookings.Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);

            return entity.ToResponse();
        }
        finally
        {
            roomLock.Release();
        }
    }

    public async Task CancelAsync(int bookingId, string? pin, CancellationToken cancellationToken)
    {
        // Order: unknown booking (404), missing or malformed PIN (400), no PIN stored (403),
        // locked after too many wrong PINs (429), wrong PIN (403).
        var pinHash = await dbContext.Bookings
            .Where(b => b.Id == bookingId)
            .Select(b => new { b.PinHash })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw BookingNotFound(bookingId);

        BookingValidator.ValidatePin(pin);

        if (pinHash.PinHash is null)
        {
            throw new ForbiddenException(BookingErrors.NoPin);
        }

        if (pinAttempts.IsLockedOut(bookingId))
        {
            throw new TooManyAttemptsException(BookingErrors.TooManyWrongPins);
        }

        if (!BookingPin.Verify(pin!, pinHash.PinHash))
        {
            pinAttempts.RecordFailure(bookingId);
            throw new ForbiddenException(BookingErrors.WrongPin);
        }

        pinAttempts.Reset(bookingId);

        // One atomic DELETE. No room lock is needed: removing a booking can only free a slot, never
        // create a double booking, and a create running at the same moment sees either state safely.
        // 0 rows means someone else cancelled it in the meantime (with the right PIN).
        var deleted = await dbContext.Bookings
            .Where(b => b.Id == bookingId)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted == 0)
        {
            throw BookingNotFound(bookingId);
        }
    }

    private static NotFoundException BookingNotFound(int bookingId) => new($"Booking {bookingId} was not found.");

    private async Task EnsureRoomExistsAsync(int roomId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Rooms.AnyAsync(r => r.Id == roomId, cancellationToken))
        {
            throw new NotFoundException($"Room {roomId} was not found.");
        }
    }

    private Task<bool> OverlapsExistingBookingAsync(ValidatedBooking booking, CancellationToken cancellationToken) =>
        dbContext.Bookings
            .Where(existing => existing.RoomId == booking.RoomId)
            .Overlapping(booking.StartTime, booking.EndTime)
            .AnyAsync(cancellationToken);
}
