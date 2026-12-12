using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public sealed class RoomService(AppDbContext dbContext, BookingValidator validator) : IRoomService
{
    public async Task<IReadOnlyList<RoomResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rooms = await dbContext.Rooms
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

        return rooms.Select(r => r.ToResponse()).ToList();
    }

    public async Task<IReadOnlyList<RoomResponse>> FindAvailableAsync(
        DateOnly date, TimeOnly startTime, TimeOnly endTime, int attendees, CancellationToken cancellationToken)
    {
        var start = date.ToDateTime(startTime);
        var end = date.ToDateTime(endTime);

        // The same time rules as a booking, so a suggested room can actually be booked for that slot.
        validator.ValidateSlot(start, end);

        var busyRoomIds = dbContext.Bookings.Overlapping(start, end).Select(b => b.RoomId);

        // A snapshot: another user may still book the room first, and creating the booking then returns 409.
        var rooms = await dbContext.Rooms
            .AsNoTracking()
            .Where(r => r.Capacity >= attendees && !busyRoomIds.Contains(r.Id))
            .OrderBy(r => r.Capacity)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

        return rooms.Select(r => r.ToResponse()).ToList();
    }
}
