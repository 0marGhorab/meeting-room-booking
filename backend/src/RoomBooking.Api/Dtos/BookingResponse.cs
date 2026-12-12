namespace RoomBooking.Api.Dtos;

/// <summary>A booking as returned by the API. Times are office time (Africa/Cairo), without an offset.</summary>
public sealed record BookingResponse(
    int Id,
    int RoomId,
    string Title,
    string BookedBy,
    DateTime StartTime,
    DateTime EndTime,
    DateTime CreatedAt);
