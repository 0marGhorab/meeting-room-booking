namespace RoomBooking.Api.Exceptions;

/// <summary>The caller may not do this (e.g. a wrong booking PIN). Mapped to 403; the message is shown to the user.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
