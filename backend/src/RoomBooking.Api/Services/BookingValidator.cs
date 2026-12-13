using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Infrastructure.Time;
using RoomBooking.Api.Models;
using static RoomBooking.Api.Services.BookingErrors;

namespace RoomBooking.Api.Services;

/// <summary>
/// Checks the booking rules that need no database (rules 2, 3 and 4 of the specification, plus
/// required fields and lengths). Every independent error is collected so the user sees them all at
/// once; a check that depends on another one passing (e.g. the 4-hour limit needs end after start)
/// is skipped instead of reporting a misleading second error.
/// </summary>
public sealed class BookingValidator(IClock clock)
{
    /// <exception cref="ValidationException">One or more rules are broken; carries every error by field.</exception>
    public ValidatedBooking Validate(CreateBookingRequest request)
    {
        var errors = new ValidationErrors();

        var title = request.Title?.Trim();
        var bookedBy = request.BookedBy?.Trim();

        CheckRequired(request, title, bookedBy, errors);
        CheckLengths(title, bookedBy, errors);

        CheckTimes(request.StartTime, request.EndTime, errors);
        CheckPinFormat(request.Pin, errors);

        if (errors.Any)
        {
            throw new ValidationException(errors.ToDictionary());
        }

        return new ValidatedBooking(request.RoomId!.Value, title!, bookedBy!, request.StartTime!.Value, request.EndTime!.Value, request.Pin!);
    }

    /// <summary>
    /// Checks only the time rules (not in the past, end after start, same day, at most 4 hours, whole
    /// one-hour slots, working hours) for a slot that is not a booking yet, e.g. when searching for a free room.
    /// </summary>
    /// <exception cref="ValidationException">One or more rules are broken; errors are keyed startTime / endTime.</exception>
    public void ValidateSlot(DateTime start, DateTime end)
    {
        var errors = new ValidationErrors();
        CheckTimes(start, end, errors);

        if (errors.Any)
        {
            throw new ValidationException(errors.ToDictionary());
        }
    }

    private void CheckTimes(DateTime? start, DateTime? end, ValidationErrors errors)
    {
        if (start is { } startTime)
        {
            CheckNotInPast(startTime, errors);
            CheckOnSlotBoundary(startTime, errors);

            if (end is { } endTime)
            {
                CheckTimeRange(startTime, endTime, errors);
            }
        }
    }

    private static void CheckRequired(CreateBookingRequest request, string? title, string? bookedBy, ValidationErrors errors)
    {
        if (request.RoomId is null) errors.Add(RoomIdField, RoomIdRequired);
        if (string.IsNullOrEmpty(title)) errors.Add(TitleField, TitleRequired);
        if (string.IsNullOrEmpty(bookedBy)) errors.Add(BookedByField, BookedByRequired);
        if (request.StartTime is null) errors.Add(StartTimeField, StartTimeRequired);
        if (request.EndTime is null) errors.Add(EndTimeField, EndTimeRequired);
    }

    /// <summary>Checks the PIN given to cancel a booking.</summary>
    /// <exception cref="ValidationException">The PIN is missing or not 4 digits; the error is keyed pin.</exception>
    public static void ValidatePin(string? pin)
    {
        var errors = new ValidationErrors();
        CheckPinFormat(pin, errors);

        if (errors.Any)
        {
            throw new ValidationException(errors.ToDictionary());
        }
    }

    private static void CheckPinFormat(string? pin, ValidationErrors errors)
    {
        if (string.IsNullOrEmpty(pin)) errors.Add(PinField, PinRequired);
        else if (!BookingPin.IsValidFormat(pin)) errors.Add(PinField, PinFormat);
    }

    /// <summary>The start of the slot "now" falls in, e.g. 10:00 at 10:06.</summary>
    private DateTime CurrentSlotStart()
    {
        var now = clock.OfficeNow;
        return now.Date.AddTicks(now.TimeOfDay.Ticks - now.TimeOfDay.Ticks % BookingRules.SlotLength.Ticks);
    }

    private static void CheckLengths(string? title, string? bookedBy, ValidationErrors errors)
    {
        if (title?.Length > Booking.TitleMaxLength) errors.Add(TitleField, TitleTooLong);
        if (bookedBy?.Length > Booking.BookedByMaxLength) errors.Add(BookedByField, BookedByTooLong);
    }

    private void CheckNotInPast(DateTime start, ValidationErrors errors)
    {
        // The hour already under way can still be booked (at 10:06, 10:00 to 11:00 is fine if free);
        // anything that starts before the current hour is in the past.
        if (start < CurrentSlotStart()) errors.Add(StartTimeField, StartInPast);
    }

    private static void CheckOnSlotBoundary(DateTime start, ValidationErrors errors)
    {
        // Slots start on the hour: 08:00, 09:00, ... (seconds and milliseconds must be zero too).
        if (start.TimeOfDay.Ticks % BookingRules.SlotLength.Ticks != 0) errors.Add(StartTimeField, StartNotOnSlot);
    }

    private static void CheckTimeRange(DateTime start, DateTime end, ValidationErrors errors)
    {
        var endIsAfterStart = end > start;
        var isSameDay = start.Date == end.Date;

        if (!endIsAfterStart) errors.Add(EndTimeField, EndNotAfterStart);
        if (!isSameDay) errors.Add(EndTimeField, NotSameDay);

        // Only meaningful for a positive duration; a negative one is already reported above.
        var tooLong = endIsAfterStart && end - start > BookingRules.MaxDuration;
        if (tooLong) errors.Add(EndTimeField, TooLong);

        // Whole one-hour slots. Only checked when the range is otherwise sensible, so "5 hours" is
        // reported as too long rather than also as "not whole hours".
        if (endIsAfterStart && isSameDay && !tooLong && (end - start).Ticks % BookingRules.SlotLength.Ticks != 0)
        {
            errors.Add(EndTimeField, NotWholeSlots);
        }

        // Only meaningful within one day; "23:00 to 01:00 next day" is a same-day problem, not a working-hours one.
        if (isSameDay)
        {
            CheckWorkingHours(start, end, errors);
        }
    }

    private static void CheckWorkingHours(DateTime start, DateTime end, ValidationErrors errors)
    {
        if (TimeOnly.FromDateTime(start) < BookingRules.OpeningTime) errors.Add(StartTimeField, OutsideWorkingHours);
        if (TimeOnly.FromDateTime(end) > BookingRules.ClosingTime) errors.Add(EndTimeField, OutsideWorkingHours);
    }

    private sealed class ValidationErrors
    {
        private readonly Dictionary<string, List<string>> _errors = new();

        public bool Any => _errors.Count > 0;

        public void Add(string field, string message)
        {
            if (!_errors.TryGetValue(field, out var messages))
            {
                _errors[field] = messages = [];
            }

            messages.Add(message);
        }

        public IDictionary<string, string[]> ToDictionary() =>
            _errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
    }
}
