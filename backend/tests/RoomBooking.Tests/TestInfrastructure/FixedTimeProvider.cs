namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>A <see cref="TimeProvider"/> with a fixed instant and a chosen machine-local time zone.</summary>
public sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => localTimeZone;
}
