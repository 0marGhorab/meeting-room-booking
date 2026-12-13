namespace RoomBooking.Api.Dtos;

/// <summary>
/// Body of <c>POST /api/bookings</c>. Every property is nullable on purpose: a missing field is
/// reported by the booking validator together with every other rule violation, in one response,
/// instead of by model binding.
/// </summary>
public sealed record CreateBookingRequest
{
    public int? RoomId { get; init; }
    public string? Title { get; init; }

    /// <summary>Name or email of the person booking.</summary>
    public string? BookedBy { get; init; }

    /// <summary>Office time (Africa/Cairo), e.g. <c>2026-12-14T09:00</c>. A value with an offset is converted.</summary>
    public DateTime? StartTime { get; init; }

    /// <summary>Office time (Africa/Cairo), e.g. <c>2026-12-14T10:00</c>. A value with an offset is converted.</summary>
    public DateTime? EndTime { get; init; }

    /// <summary>4 digits chosen by the person booking, e.g. <c>"0427"</c>. Needed to cancel the booking; never returned.</summary>
    public string? Pin { get; init; }
}
