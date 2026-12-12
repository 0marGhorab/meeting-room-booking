namespace RoomBooking.Api.Exceptions;

/// <summary>The requested room or booking does not exist. Mapped to 404; the message is shown to the user.</summary>
public sealed class NotFoundException(string message) : Exception(message);
