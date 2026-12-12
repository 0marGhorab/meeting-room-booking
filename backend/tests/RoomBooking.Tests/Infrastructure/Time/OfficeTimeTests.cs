using RoomBooking.Api.Infrastructure.Time;
using RoomBooking.Tests.TestInfrastructure;

namespace RoomBooking.Tests.Infrastructure.Time;

public class OfficeTimeTests
{
    private static readonly TimeZoneInfo Cairo = OfficeTime.FindTimeZone("Africa/Cairo");

    [Theory]
    // Winter: Egypt is on UTC+2.
    [InlineData("2026-12-14T08:00:00+00:00", "2026-12-14T10:00:00")]
    // Summer: Egypt observes daylight saving time (UTC+3) between late April and late October.
    [InlineData("2026-07-01T08:00:00+00:00", "2026-07-01T11:00:00")]
    // A UTC instant late in the evening falls on the next office day.
    [InlineData("2026-12-14T23:30:00+00:00", "2026-12-15T01:30:00")]
    public void ToOffice_ConvertsInstantToCairoWallClock(string instant, string expectedOfficeTime)
    {
        var result = OfficeTime.ToOffice(DateTimeOffset.Parse(instant), Cairo);

        Assert.Equal(DateTime.Parse(expectedOfficeTime), result);
        Assert.Equal(DateTimeKind.Unspecified, result.Kind);
    }

    [Fact]
    public void OfficeClock_ReturnsCairoTime_RegardlessOfMachineTimeZone()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 14, 7, 30, 0, TimeSpan.Zero), tokyo);
        var clock = new OfficeClock(timeProvider, Cairo);

        var now = clock.OfficeNow;

        Assert.Equal(new DateTime(2026, 12, 14, 9, 30, 0), now);
        Assert.Equal(DateTimeKind.Unspecified, now.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Mars/Olympus_Mons")]
    public void FindTimeZone_WithMissingOrUnknownId_FailsWithClearMessage(string? timeZoneId)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => OfficeTime.FindTimeZone(timeZoneId));

        Assert.Contains("office time zone", exception.Message);
    }
}
