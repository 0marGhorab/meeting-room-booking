using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public interface IRoomService
{
    /// <summary>All rooms, ordered by id.</summary>
    Task<IReadOnlyList<RoomResponse>> GetAllAsync(CancellationToken cancellationToken);
}
