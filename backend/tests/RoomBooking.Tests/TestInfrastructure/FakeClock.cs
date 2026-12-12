using RoomBooking.Api.Infrastructure.Time;

namespace RoomBooking.Tests.TestInfrastructure;

/// <summary>An <see cref="IClock"/> frozen at a chosen office time, settable during a test.</summary>
public sealed class FakeClock(DateTime officeNow) : IClock
{
    public DateTime OfficeNow { get; set; } = officeNow;
}
