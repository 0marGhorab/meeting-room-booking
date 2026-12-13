namespace RoomBooking.Api.Infrastructure.Errors;

/// <summary>The fixed <c>title</c> of each error response. The specific message is in <c>detail</c> or <c>errors</c>.</summary>
public static class ErrorTitles
{
    public const string Validation = "One or more validation errors occurred.";
    public const string NotFound = "Resource not found.";
    public const string Conflict = "Booking conflict.";
    public const string Forbidden = "Not allowed.";
    public const string TooManyAttempts = "Too many attempts.";
    public const string Unexpected = "An unexpected error occurred.";
}
