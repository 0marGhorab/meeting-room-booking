using RoomBooking.Api.Dtos;
using RoomBooking.Api.Models;

namespace RoomBooking.Tests.Dtos;

public class DtoMappingsTests
{
    [Fact]
    public void Room_MapsEveryField()
    {
        var room = new Room { Id = 3, Name = "Luxor", Capacity = 4, Floor = 2 };

        Assert.Equal(new RoomResponse(3, "Luxor", 4, 2), room.ToResponse());
    }

    [Fact]
    public void Booking_MapsEveryField()
    {
        var booking = new Booking
        {
            Id = 7,
            RoomId = 1,
            Title = "Sprint planning",
            BookedBy = "test.user@example.com",
            StartTime = new DateTime(2026, 12, 14, 10, 0, 0),
            EndTime = new DateTime(2026, 12, 14, 11, 0, 0),
            CreatedAt = new DateTime(2026, 12, 12, 9, 0, 0),
        };

        var expected = new BookingResponse(7, 1, "Sprint planning", "test.user@example.com",
            booking.StartTime, booking.EndTime, booking.CreatedAt);
        Assert.Equal(expected, booking.ToResponse());
    }
}
