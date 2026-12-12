namespace RoomBooking.Api.Infrastructure.Locking;

/// <summary>
/// Hands out one lock per room so that "check for overlap, then insert" runs for one request at a time
/// per room. Must be registered as a singleton: a new provider per request would hand every request
/// its own lock, and nothing would be serialised.
/// </summary>
public interface IRoomLockProvider
{
    /// <summary>Returns the same <see cref="SemaphoreSlim"/> instance for the same room, every time.</summary>
    SemaphoreSlim GetLock(int roomId);
}
