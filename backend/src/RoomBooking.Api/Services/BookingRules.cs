namespace RoomBooking.Api.Services;

/// <summary>The fixed booking limits from the specification, plus the one-hour slot grid, in one place.</summary>
public static class BookingRules
{
    public static readonly TimeOnly OpeningTime = new(8, 0);
    public static readonly TimeOnly ClosingTime = new(20, 0);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);

    /// <summary>Every booking is one fixed slot of this length that starts on a slot boundary (08:00, 09:00, ...).</summary>
    public static readonly TimeSpan SlotLength = TimeSpan.FromHours(1);
}
