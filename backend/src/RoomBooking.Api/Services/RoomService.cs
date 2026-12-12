using Microsoft.EntityFrameworkCore;
using RoomBooking.Api.Data;
using RoomBooking.Api.Dtos;

namespace RoomBooking.Api.Services;

public sealed class RoomService(AppDbContext dbContext) : IRoomService
{
    public async Task<IReadOnlyList<RoomResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await dbContext.Rooms
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new RoomResponse(r.Id, r.Name, r.Capacity, r.Floor))
            .ToListAsync(cancellationToken);
}
