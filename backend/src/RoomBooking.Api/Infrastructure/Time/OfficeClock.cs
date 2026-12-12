namespace RoomBooking.Api.Infrastructure.Time;

/// <summary>
/// Reads the current instant from <see cref="TimeProvider"/> and converts it to office wall-clock time.
/// Only the UTC instant is used, so the result does not depend on the server machine's time zone.
/// </summary>
public sealed class OfficeClock(TimeProvider timeProvider, TimeZoneInfo officeTimeZone) : IClock
{
    public DateTime OfficeNow => OfficeTime.ToOffice(timeProvider.GetUtcNow(), officeTimeZone);
}
