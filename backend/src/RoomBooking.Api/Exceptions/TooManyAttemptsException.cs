namespace RoomBooking.Api.Exceptions;

/// <summary>Too many failed attempts (e.g. wrong PINs). Mapped to 429; the message is shown to the user.</summary>
public sealed class TooManyAttemptsException(string message) : Exception(message);
