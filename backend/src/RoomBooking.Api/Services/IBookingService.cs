using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public interface IBookingService
{
    /// <exception cref="Exceptions.NotFoundException">The booking does not exist.</exception>
    Task<BookingResponse> GetByIdAsync(int bookingId, CancellationToken cancellationToken);

    /// <summary>The room's bookings that start on the given office day, ordered by start time.</summary>
    /// <exception cref="Exceptions.NotFoundException">The room does not exist.</exception>
    Task<IReadOnlyList<BookingResponse>> GetForRoomAndDayAsync(int roomId, DateOnly date, CancellationToken cancellationToken);

    /// <summary>Creates a booking after checking every booking rule.</summary>
    /// <exception cref="Exceptions.ValidationException">The request is incomplete or breaks a time rule.</exception>
    /// <exception cref="Exceptions.NotFoundException">The room does not exist.</exception>
    /// <exception cref="Exceptions.ConflictException">The slot overlaps an existing booking in the same room.</exception>
    Task<BookingResponse> CreateAsync(CreateBookingRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels (deletes) a booking, only with the 4-digit PIN chosen when it was made. There are no user
    /// accounts: the PIN is what proves the caller made the booking.
    /// </summary>
    /// <exception cref="Exceptions.NotFoundException">The booking does not exist.</exception>
    Task CancelAsync(int bookingId, string? pin, CancellationToken cancellationToken);
}
