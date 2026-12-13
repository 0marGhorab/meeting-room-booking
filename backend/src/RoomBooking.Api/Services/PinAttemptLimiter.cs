using System.Collections.Concurrent;
using RoomBooking.Api.Infrastructure.Time;

namespace RoomBooking.Api.Services;

/// <summary>
/// Stops guessing a booking's PIN: after <see cref="MaxFailures"/> wrong PINs for one booking, cancelling
/// it is blocked for <see cref="LockoutPeriod"/>. With 10,000 possible PINs that makes guessing impractical.
/// In memory, so it resets when the API restarts and is per server instance.
/// </summary>
public sealed class PinAttemptLimiter(IClock clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockoutPeriod = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<int, Failures> _failures = new();

    public bool IsLockedOut(int bookingId) =>
        _failures.TryGetValue(bookingId, out var failures)
        && failures.Count >= MaxFailures
        && clock.OfficeNow - failures.Last < LockoutPeriod;

    public void RecordFailure(int bookingId) =>
        _failures.AddOrUpdate(
            bookingId,
            _ => new Failures(1, clock.OfficeNow),
            // A failure after an expired lockout starts counting again.
            (_, previous) => clock.OfficeNow - previous.Last >= LockoutPeriod
                ? new Failures(1, clock.OfficeNow)
                : new Failures(previous.Count + 1, clock.OfficeNow));

    public void Reset(int bookingId) => _failures.TryRemove(bookingId, out _);

    private sealed record Failures(int Count, DateTime Last);
}
