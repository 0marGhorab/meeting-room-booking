using System.Text.Json;
using RoomBooking.Api.Infrastructure.Time;

namespace RoomBooking.Tests.Infrastructure.Time;

public class OfficeDateTimeJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new OfficeDateTimeJsonConverter(OfficeTime.FindTimeZone("Africa/Cairo")) },
    };

    private sealed record Payload(DateTime? StartTime);

    [Theory]
    // No offset: already office time, unchanged.
    [InlineData("2026-12-14T10:00:00", "2026-12-14T10:00:00")]
    [InlineData("2026-12-14T10:00", "2026-12-14T10:00:00")]
    // Z: converted from UTC (Cairo is UTC+2 in December).
    [InlineData("2026-12-14T08:00:00Z", "2026-12-14T10:00:00")]
    // Explicit offsets: converted to Cairo.
    [InlineData("2026-12-14T10:00:00+02:00", "2026-12-14T10:00:00")]
    [InlineData("2026-12-14T09:00:00+01:00", "2026-12-14T10:00:00")]
    [InlineData("2026-12-14T12:00:00+04:00", "2026-12-14T10:00:00")]
    public void Read_ReturnsOfficeWallClockTime(string input, string expected)
    {
        var payload = Deserialize(input);

        Assert.Equal(DateTime.Parse(expected), payload.StartTime);
        Assert.Equal(DateTimeKind.Unspecified, payload.StartTime!.Value.Kind);
    }

    [Theory]
    [InlineData("\"not-a-date\"")]
    [InlineData("\"14/12/2026 10:00\"")]
    [InlineData("\"2026-12-14 10:00\"")]
    [InlineData("\"\"")]
    [InlineData("20261214")]
    public void Read_InvalidValue_FailsWithClearMessage(string jsonValue)
    {
        var json = $$"""{"StartTime": {{jsonValue}}}""";

        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Payload>(json, Options));

        Assert.Contains("ISO 8601", exception.Message);
    }

    [Fact]
    public void Read_Null_ForNullableProperty_ReturnsNull()
    {
        var payload = JsonSerializer.Deserialize<Payload>("""{"StartTime": null}""", Options)!;

        Assert.Null(payload.StartTime);
    }

    [Fact]
    public void Write_OutputsOfficeTimeWithoutOffset()
    {
        var json = JsonSerializer.Serialize(new Payload(new DateTime(2026, 12, 14, 10, 0, 0)), Options);

        Assert.Equal("""{"StartTime":"2026-12-14T10:00:00"}""", json);
    }

    private static Payload Deserialize(string startTime) =>
        JsonSerializer.Deserialize<Payload>($$"""{"StartTime": "{{startTime}}"}""", Options)!;
}
