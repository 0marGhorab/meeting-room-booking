using RoomBooking.Api.Models;

namespace RoomBooking.Api.Services;

/// <summary>The field keys and user-facing messages of booking validation errors.</summary>
public static class BookingErrors
{
    // Keys match the JSON property names of CreateBookingRequest, so the frontend can show each error under its field.
    public const string RoomIdField = "roomId";
    public const string TitleField = "title";
    public const string BookedByField = "bookedBy";
    public const string StartTimeField = "startTime";
    public const string EndTimeField = "endTime";
    public const string PinField = "pin";

    public const string RoomIdRequired = "Room is required.";
    public const string TitleRequired = "Title is required.";
    public const string BookedByRequired = "Booked by is required.";
    public const string StartTimeRequired = "Start time is required.";
    public const string EndTimeRequired = "End time is required.";
    public const string PinRequired = "PIN is required.";
    public const string PinFormat = "PIN must be exactly 4 digits.";
    public const string WrongPin = "The PIN is incorrect.";
    public const string NoPin = "This booking has no PIN, so it cannot be cancelled here.";
    public static readonly string TooManyWrongPins =
        $"Too many wrong PINs. Try again in {PinAttemptLimiter.LockoutPeriod.TotalMinutes:0} minutes.";

    public static readonly string TitleTooLong = $"Title cannot be longer than {Booking.TitleMaxLength} characters.";
    public static readonly string BookedByTooLong = $"Booked by cannot be longer than {Booking.BookedByMaxLength} characters.";

    public const string EndNotAfterStart = "End time must be after start time.";
    public const string NotSameDay = "Booking must start and end on the same day.";
    public static readonly string TooLong = $"Booking cannot be longer than {BookingRules.MaxDuration.TotalHours:0} hours.";
    public const string StartInPast = "Booking start time cannot be in the past.";
    public static readonly string OutsideWorkingHours =
        $"Bookings must be between {BookingRules.OpeningTime:HH\\:mm} and {BookingRules.ClosingTime:HH\\:mm}.";
    public const string StartNotOnSlot = "Start time must be on the hour, e.g. 09:00.";
    public const string NotWholeSlots = "Booking must last whole hours, e.g. 09:00 to 11:00.";
}
