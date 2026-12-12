namespace RoomBooking.Api.Services;

/// <summary>The fixed booking limits from the specification, in one place.</summary>
public static class BookingRules
{
    public static readonly TimeOnly OpeningTime = new(8, 0);
    public static readonly TimeOnly ClosingTime = new(20, 0);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);
}
