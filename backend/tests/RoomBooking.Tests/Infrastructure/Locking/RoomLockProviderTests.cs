using RoomBooking.Api.Infrastructure.Locking;

namespace RoomBooking.Tests.Infrastructure.Locking;

public class RoomLockProviderTests
{
    private readonly RoomLockProvider _provider = new();

    [Fact]
    public void SameRoom_GetsTheSameLock()
    {
        Assert.Same(_provider.GetLock(1), _provider.GetLock(1));
    }

    [Fact]
    public void DifferentRooms_GetDifferentLocks()
    {
        Assert.NotSame(_provider.GetLock(1), _provider.GetLock(2));
    }

    [Fact]
    public void Lock_AllowsOneHolderAtATime()
    {
        var roomLock = _provider.GetLock(1);

        Assert.True(roomLock.Wait(0));
        Assert.False(roomLock.Wait(0));
        roomLock.Release();
    }

    [Fact]
    public async Task ConcurrentFirstRequests_ForTheSameRoom_AllGetTheSameLock()
    {
        var locks = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => _provider.GetLock(3))));

        Assert.All(locks, l => Assert.Same(locks[0], l));
    }
}
