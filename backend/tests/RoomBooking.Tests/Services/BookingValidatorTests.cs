using RoomBooking.Api.Dtos;
using RoomBooking.Api.Exceptions;
using RoomBooking.Api.Models;
using RoomBooking.Api.Services;
using RoomBooking.Tests.TestInfrastructure;
using static RoomBooking.Api.Services.BookingErrors;

namespace RoomBooking.Tests.Services;

public class BookingValidatorTests
{
    // "Now" is early morning on the booking day, so every slot of that day is in the future
    // and the working-hours tests are not mixed up with the past rule.
    private static readonly DateTime Day = new(2026, 12, 14);
    private readonly FakeClock _clock = new(Day.AddHours(7));
    private readonly BookingValidator _validator;

    public BookingValidatorTests()
    {
        _validator = new BookingValidator(_clock);
    }

    // ---- Valid request -------------------------------------------------------------------

    [Fact]
    public void ValidRequest_ReturnsValidatedBooking_WithTrimmedText()
    {
        var request = Request("09:00", "10:00") with { Title = "  Sprint planning ", BookedBy = " test.user@example.com " };

        var result = _validator.Validate(request);

        Assert.Equal(new ValidatedBooking(1, "Sprint planning", "test.user@example.com", At("09:00"), At("10:00"), "1234"), result);
    }

    // ---- Required fields and lengths -----------------------------------------------------

    [Fact]
    public void MissingFields_AreAllReportedTogether_WithoutDependentErrors()
    {
        var errors = ValidationErrors(new CreateBookingRequest());

        Assert.Equal(6, errors.Count);
        Assert.Equal([PinRequired], errors[PinField]);
        Assert.Equal([RoomIdRequired], errors[RoomIdField]);
        Assert.Equal([TitleRequired], errors[TitleField]);
        Assert.Equal([BookedByRequired], errors[BookedByField]);
        Assert.Equal([StartTimeRequired], errors[StartTimeField]);
        Assert.Equal([EndTimeRequired], errors[EndTimeField]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankTitleAndBookedBy_AreReportedAsRequired(string blank)
    {
        var errors = ValidationErrors(Request("09:00", "10:00") with { Title = blank, BookedBy = blank });

        Assert.Equal([TitleRequired], errors[TitleField]);
        Assert.Equal([BookedByRequired], errors[BookedByField]);
    }

    [Fact]
    public void MissingEndTime_ChecksStartTimeOnly()
    {
        _clock.OfficeNow = Day.AddHours(12);

        var errors = ValidationErrors(Request("09:00", "10:00") with { EndTime = null });

        Assert.Equal([StartInPast], errors[StartTimeField]);
        Assert.Equal([EndTimeRequired], errors[EndTimeField]);
    }

    [Fact]
    public void TextAtMaxLength_IsAccepted()
    {
        var request = Request("09:00", "10:00") with
        {
            Title = new string('t', Booking.TitleMaxLength),
            BookedBy = new string('b', Booking.BookedByMaxLength),
        };

        _validator.Validate(request);
    }

    [Fact]
    public void TextOverMaxLength_IsRejected()
    {
        var request = Request("09:00", "10:00") with
        {
            Title = new string('t', Booking.TitleMaxLength + 1),
            BookedBy = new string('b', Booking.BookedByMaxLength + 1),
        };

        var errors = ValidationErrors(request);

        Assert.Equal([TitleTooLong], errors[TitleField]);
        Assert.Equal([BookedByTooLong], errors[BookedByField]);
    }

    // ---- Rule 2: end after start, not in the past -----------------------------------------

    [Fact]
    public void EndEqualToStart_IsRejected()
    {
        var errors = ValidationErrors(Request("10:00", "10:00"));

        Assert.Equal([EndNotAfterStart], errors[EndTimeField]);
    }

    [Fact]
    public void EndBeforeStart_IsRejected()
    {
        var errors = ValidationErrors(Request("11:00", "10:00"));

        Assert.Equal([EndNotAfterStart], errors[EndTimeField]);
    }

    [Fact]
    public void NegativeDuration_DoesNotSlipThroughOrTriggerTheFourHourCheck()
    {
        // 19:00 back to 09:00 is -10 hours: only "end after start" applies.
        var errors = ValidationErrors(Request("19:00", "09:00"));

        Assert.Equal([EndNotAfterStart], errors[EndTimeField]);
        Assert.Single(errors);
    }

    [Fact]
    public void TheHourAlreadyUnderWay_CanStillBeBooked()
    {
        // At 10:06, 10:00 to 11:00 has started but is still bookable (and 10:00 to 12:00 too).
        _clock.OfficeNow = At("10:06");

        _validator.Validate(Request("10:00", "11:00"));
        _validator.Validate(Request("10:00", "12:00"));
    }

    [Fact]
    public void StartBeforeTheCurrentHour_IsRejected()
    {
        _clock.OfficeNow = At("10:06");

        var errors = ValidationErrors(Request("09:00", "10:00"));

        Assert.Equal([StartInPast], errors[StartTimeField]);
        Assert.Single(errors);
    }

    [Fact]
    public void StartExactlyNow_IsAccepted()
    {
        _clock.OfficeNow = At("10:00");

        _validator.Validate(Request("10:00", "11:00"));
    }

    [Fact]
    public void StartAfterNow_IsAccepted()
    {
        _clock.OfficeNow = At("09:59");

        _validator.Validate(Request("10:00", "11:00"));
    }

    [Fact]
    public void BookingOnAPastDay_IsRejected()
    {
        _clock.OfficeNow = Day.AddDays(1).AddHours(9);

        var errors = ValidationErrors(Request("10:00", "11:00"));

        Assert.Equal([StartInPast], errors[StartTimeField]);
    }

    // ---- Rule 3: working hours, same day ---------------------------------------------------

    [Theory]
    [InlineData("08:00", "09:00")] // starts exactly at opening
    [InlineData("19:00", "20:00")] // ends exactly at closing
    [InlineData("13:00", "14:00")]
    public void WithinWorkingHours_IsAccepted(string start, string end)
    {
        _validator.Validate(Request(start, end));
    }

    [Fact]
    public void StartBeforeOpening_IsRejectedOnStartTime()
    {
        var errors = ValidationErrors(Request("07:00", "08:00"));

        Assert.Equal([OutsideWorkingHours], errors[StartTimeField]);
        Assert.Single(errors);
    }

    [Fact]
    public void EndAfterClosing_IsRejectedOnEndTime()
    {
        var errors = ValidationErrors(Request("20:00", "21:00"));

        Assert.Equal([OutsideWorkingHours], errors[EndTimeField]);
        Assert.Single(errors);
    }

    [Fact]
    public void AcrossMidnight_ReportsSameDayError_NotAMisleadingWorkingHoursError()
    {
        var request = Request("09:00", "10:00") with { StartTime = At("23:00"), EndTime = Day.AddDays(1).AddHours(1) };

        var errors = ValidationErrors(request);

        Assert.Equal([NotSameDay], errors[EndTimeField]);
        Assert.Single(errors);
    }

    // ---- Rule 4: at most 4 hours ------------------------------------------------------------

    [Fact]
    public void ExactlyFourHours_IsAccepted()
    {
        _validator.Validate(Request("09:00", "13:00"));
    }

    [Fact]
    public void FourHoursAndOneMinute_IsRejected()
    {
        var errors = ValidationErrors(Request("09:00", "13:01"));

        Assert.Equal([TooLong], errors[EndTimeField]);
        Assert.Single(errors);
    }

    // ---- Whole one-hour slots ---------------------------------------------------------------

    [Theory]
    [InlineData("09:00", "10:00")]
    [InlineData("09:00", "11:00")]
    [InlineData("16:00", "20:00")]
    public void ConsecutiveWholeHours_AreAccepted(string start, string end)
    {
        _validator.Validate(Request(start, end));
    }

    [Theory]
    [InlineData("09:30", "10:30")]
    [InlineData("09:00:30", "10:00:30")] // seconds count too
    public void StartNotOnTheHour_IsRejectedOnStartTime(string start, string end)
    {
        var errors = ValidationErrors(Request(start, end));

        Assert.Equal([StartNotOnSlot], errors[StartTimeField]);
        Assert.Single(errors);
    }

    [Theory]
    [InlineData("09:00", "09:30")]
    [InlineData("09:00", "09:59")]
    [InlineData("09:00", "10:01")]
    [InlineData("09:00", "11:30")]
    public void NotWholeHours_IsRejectedOnEndTime(string start, string end)
    {
        var errors = ValidationErrors(Request(start, end));

        Assert.Equal([NotWholeSlots], errors[EndTimeField]);
        Assert.Single(errors);
    }

    [Fact]
    public void ValidateSlot_AppliesTheSlotRules()
    {
        var exception = Assert.Throws<ValidationException>(() => _validator.ValidateSlot(At("09:15"), At("11:00")));

        Assert.Equal([StartNotOnSlot], exception.Errors[StartTimeField]);
        Assert.Equal([NotWholeSlots], exception.Errors[EndTimeField]);
    }

    // ---- PIN ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("0000")]
    [InlineData("0427")]
    [InlineData("9999")]
    public void FourDigitPin_IsAccepted(string pin)
    {
        Assert.Equal(pin, _validator.Validate(Request("09:00", "10:00") with { Pin = pin }).Pin);
    }

    [Theory]
    [InlineData("", "PIN is required.")]
    [InlineData("123", "PIN must be exactly 4 digits.")]
    [InlineData("12345", "PIN must be exactly 4 digits.")]
    [InlineData("abcd", "PIN must be exactly 4 digits.")]
    [InlineData("1234 ", "PIN must be exactly 4 digits.")]
    [InlineData("١٢٣٤", "PIN must be exactly 4 digits.")]
    public void BadPin_IsRejectedOnPin(string pin, string message)
    {
        var errors = ValidationErrors(Request("09:00", "10:00") with { Pin = pin });

        Assert.Equal([message], errors[PinField]);
        Assert.Single(errors);
    }

    // ---- Several rules at once --------------------------------------------------------------

    [Fact]
    public void SeveralBrokenRules_AreAllReportedTogether()
    {
        // In the past, starts before opening, and 5 hours long; the title is also missing.
        _clock.OfficeNow = Day.AddDays(1);

        var errors = ValidationErrors(Request("07:00", "12:00") with { Title = null });

        Assert.Equal([TitleRequired], errors[TitleField]);
        Assert.Equal([StartInPast, OutsideWorkingHours], errors[StartTimeField]);
        Assert.Equal([TooLong], errors[EndTimeField]);
    }

    [Fact]
    public void MessagesBuiltFromRuleConstants_ReadCorrectly()
    {
        Assert.Equal("Bookings must be between 08:00 and 20:00.", OutsideWorkingHours);
        Assert.Equal("Booking cannot be longer than 4 hours.", TooLong);
        Assert.Equal("Start time must be on the hour, e.g. 09:00.", StartNotOnSlot);
        Assert.Equal("Booking must last whole hours, e.g. 09:00 to 11:00.", NotWholeSlots);
        Assert.Equal("Title cannot be longer than 100 characters.", TitleTooLong);
        Assert.Equal("Booked by cannot be longer than 254 characters.", BookedByTooLong);
    }

    [Fact]
    public void ValidationFailure_ThrowsValidationException()
    {
        var exception = Assert.Throws<ValidationException>(() => _validator.Validate(new CreateBookingRequest()));

        Assert.NotEmpty(exception.Errors);
    }

    // ---- Helpers ------------------------------------------------------------------------------

    private static DateTime At(string time) => Day.Add(TimeSpan.Parse(time));

    private static CreateBookingRequest Request(string start, string end) => new()
    {
        RoomId = 1,
        Title = "Sprint planning",
        BookedBy = "test.user@example.com",
        StartTime = At(start),
        EndTime = At(end),
        Pin = "1234",
    };

    private IDictionary<string, string[]> ValidationErrors(CreateBookingRequest request) =>
        Assert.Throws<ValidationException>(() => _validator.Validate(request)).Errors;
}
