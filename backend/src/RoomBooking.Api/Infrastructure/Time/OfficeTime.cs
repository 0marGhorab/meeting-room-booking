namespace RoomBooking.Api.Infrastructure.Time;

public static class OfficeTime
{
    /// <summary>Converts an instant to office wall-clock time, with <see cref="DateTimeKind.Unspecified"/>.</summary>
    public static DateTime ToOffice(DateTimeOffset instant, TimeZoneInfo officeTimeZone)
    {
        var officeWallClock = TimeZoneInfo.ConvertTime(instant, officeTimeZone).DateTime;
        return DateTime.SpecifyKind(officeWallClock, DateTimeKind.Unspecified);
    }

    /// <summary>Resolves the configured office time zone (an IANA id such as <c>Africa/Cairo</c>).</summary>
    public static TimeZoneInfo FindTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new InvalidOperationException("The office time zone is not configured. Set 'Office:TimeZoneId', e.g. 'Africa/Cairo'.");
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new InvalidOperationException($"The office time zone '{timeZoneId}' was not found on this machine.", ex);
        }
    }
}
