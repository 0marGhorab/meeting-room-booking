using RoomBooking.Api.Models;

namespace RoomBooking.Api.Data;

/// <summary>The fixed set of office rooms. There is no room management screen, so this is the source of truth.</summary>
public static class RoomSeedData
{
    public static readonly IReadOnlyList<Room> Rooms =
    [
        new Room { Id = 1, Name = "Nile", Capacity = 8, Floor = 1 },
        new Room { Id = 2, Name = "Pyramids", Capacity = 12, Floor = 1 },
        new Room { Id = 3, Name = "Luxor", Capacity = 4, Floor = 2 },
        new Room { Id = 4, Name = "Aswan", Capacity = 6, Floor = 2 },
        new Room { Id = 5, Name = "Alexandria Boardroom", Capacity = 20, Floor = 3 },
    ];
}
