namespace RoomBooking.Api.Services;

/// <summary>
/// A booking request that passed every rule that needs no database: all fields present (trimmed),
/// times consistent, within working hours and not in the past, and a 4-digit PIN.
/// </summary>
public sealed record ValidatedBooking(int RoomId, string Title, string BookedBy, DateTime StartTime, DateTime EndTime, string Pin);
