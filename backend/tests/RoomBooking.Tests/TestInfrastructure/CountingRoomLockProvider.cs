using RoomBooking.Api.Infrastructure.Locking;

namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>Wraps the real provider and counts how often a lock was requested.</summary>
public sealed class CountingRoomLockProvider : IRoomLockProvider
{
    private readonly RoomLockProvider _inner = new();

    public int GetLockCalls { get; private set; }

    public SemaphoreSlim GetLock(int roomId)
    {
        GetLockCalls++;
        return _inner.GetLock(roomId);
    }
}
