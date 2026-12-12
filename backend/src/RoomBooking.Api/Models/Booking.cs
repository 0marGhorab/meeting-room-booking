namespace RoomBooking.Api.Models;

/// <summary>
/// A room reservation. All times are office wall-clock time (Africa/Cairo), stored with
/// <see cref="DateTimeKind.Unspecified"/>.
/// </summary>
public class Booking
{
    public const int TitleMaxLength = 100;

    // 254 is the practical maximum length of an email address (RFC 5321).
    public const int BookedByMaxLength = 254;

    public int Id { get; set; }
    public int RoomId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string BookedBy { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    /// <summary>Set by the server when the booking is created; never taken from the client.</summary>
    public DateTime CreatedAt { get; set; }
}
