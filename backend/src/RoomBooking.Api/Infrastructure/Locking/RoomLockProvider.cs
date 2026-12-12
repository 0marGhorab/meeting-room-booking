using System.Collections.Concurrent;

namespace RoomBooking.Api.Infrastructure.Locking;

/// <summary>
/// In-process per-room locks. Works for a single API instance only; several instances would need a
/// database-level guarantee or a distributed lock (see README). Entries are never removed, which is
/// fine because the set of rooms is small and fixed.
/// </summary>
public sealed class RoomLockProvider : IRoomLockProvider
{
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _locks = new();

    public SemaphoreSlim GetLock(int roomId) => _locks.GetOrAdd(roomId, _ => new SemaphoreSlim(1, 1));
}
