namespace RoomBooking.Api.Exceptions;

/// <summary>The request breaks one or more rules. Mapped to 400 with every error, keyed by field.</summary>
public sealed class ValidationException(IDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
