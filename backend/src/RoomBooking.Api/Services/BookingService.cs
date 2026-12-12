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
    IClock clock) : IBookingService
{
    public const string OverlapMessage = "This room is already booked for the selected time.";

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

    private async Task EnsureRoomExistsAsync(int roomId, CancellationToken cancellationToken)
    {
        if (!await dbContext.Rooms.AnyAsync(r => r.Id == roomId, cancellationToken))
        {
            throw new NotFoundException($"Room {roomId} was not found.");
        }
    }

    /// <summary>
    /// Two time ranges overlap when each starts before the other ends. The comparisons are strict, so
    /// back-to-back bookings (one ends at 10:00, the next starts at 10:00) do not count as overlapping.
    /// </summary>
    private Task<bool> OverlapsExistingBookingAsync(ValidatedBooking booking, CancellationToken cancellationToken) =>
        dbContext.Bookings.AnyAsync(
            existing => existing.RoomId == booking.RoomId
                && existing.StartTime < booking.EndTime
                && existing.EndTime > booking.StartTime,
            cancellationToken);
}
