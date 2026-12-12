using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public interface IBookingService
{
    /// <summary>Creates a booking after checking every booking rule.</summary>
    /// <exception cref="Exceptions.ValidationException">The request is incomplete or breaks a time rule.</exception>
    /// <exception cref="Exceptions.NotFoundException">The room does not exist.</exception>
    /// <exception cref="Exceptions.ConflictException">The slot overlaps an existing booking in the same room.</exception>
    Task<BookingResponse> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken);
}
