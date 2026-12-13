namespace RoomBooking.Api.Services;

/// <summary>The fixed booking limits from the specification, plus the one-hour slot grid, in one place.</summary>
public static class BookingRules
{
    public static readonly TimeOnly OpeningTime = new(8, 0);
    public static readonly TimeOnly ClosingTime = new(20, 0);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);

    /// <summary>
    /// Bookings are made of consecutive slots of this length: they start on a slot boundary (08:00, 09:00, ...)
    /// and last a whole number of slots, up to <see cref="MaxDuration"/>.
    /// </summary>
    public static readonly TimeSpan SlotLength = TimeSpan.FromHours(1);
}
