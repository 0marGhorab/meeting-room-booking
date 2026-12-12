namespace RoomBooking.Api.Infrastructure.Time;

/// <summary>
/// The only source of "now" for business code. Never call <see cref="DateTime.Now"/> or
/// <see cref="DateTime.UtcNow"/> directly, so the booking rules can be tested at any fixed time.
/// </summary>
public interface IClock
{
    /// <summary>The current office wall-clock time (<see cref="DateTimeKind.Unspecified"/>).</summary>
    DateTime OfficeNow { get; }
}
