using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public interface IRoomService
{
    /// <summary>All rooms, ordered by id.</summary>
    Task<IReadOnlyList<RoomResponse>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Rooms with room for <paramref name="attendees"/> people and no booking overlapping the slot, best
    /// fit first: the smallest room that is big enough, so larger rooms stay free for larger groups.
    /// </summary>
    /// <exception cref="Exceptions.ValidationException">The slot breaks a booking time rule.</exception>
    Task<IReadOnlyList<RoomResponse>> FindAvailableAsync(
        DateOnly date, TimeOnly startTime, TimeOnly endTime, int attendees, CancellationToken cancellationToken);
}
