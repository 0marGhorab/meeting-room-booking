using RoomBooking.Api.Data;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Services;

public class RoomServiceTests : IDisposable
{
    private readonly SqliteTestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task GetAll_ReturnsSeededRooms_OrderedById()
    {
        await using var context = _database.CreateContext();

        var rooms = await new RoomService(context).GetAllAsync(CancellationToken.None);

        Assert.Equal(RoomSeedData.Rooms.Select(r => r.Id), rooms.Select(r => r.Id));
        Assert.Equal("Nile", rooms[0].Name);
        Assert.Equal(8, rooms[0].Capacity);
        Assert.Equal(1, rooms[0].Floor);
    }
}
