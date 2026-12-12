namespace RoomBooking.Api.Exceptions;

/// <summary>The request clashes with an existing booking. Mapped to 409; the message is shown to the user.</summary>
public sealed class ConflictException(string message) : Exception(message);
