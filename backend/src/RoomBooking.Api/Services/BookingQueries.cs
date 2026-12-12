using RoomBooking.Api.Models;

namespace RoomBooking.Api.Services;

/// <summary>Query building blocks shared by the booking and room services, so they agree on what "overlapping" means.</summary>
public static class BookingQueries
{
    /// <summary>
    /// Bookings that overlap the range [start, end). Two ranges overlap when each starts before the other
    /// ends. The comparisons are strict, so back-to-back bookings (one ends at 10:00, the next starts at
    /// 10:00) do not overlap.
    /// </summary>
    public static IQueryable<Booking> Overlapping(this IQueryable<Booking> bookings, DateTime start, DateTime end) =>
        bookings.Where(existing => existing.StartTime < end && existing.EndTime > start);
}
