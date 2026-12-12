using RoomBooking.Api.Models;

namespace RoomBooking.Api.Dtos;

/// <summary>Entity to response mappings, kept in one place so entities never leave the API by accident.</summary>
public static class DtoMappings
{
    public static RoomResponse ToResponse(this Room room) =>
        new(room.Id, room.Name, room.Capacity, room.Floor);

    public static BookingResponse ToResponse(this Booking booking) =>
        new(booking.Id, booking.RoomId, booking.Title, booking.BookedBy, booking.StartTime, booking.EndTime, booking.CreatedAt);
}
