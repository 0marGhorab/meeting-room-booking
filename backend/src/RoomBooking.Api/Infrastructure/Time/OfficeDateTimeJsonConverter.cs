using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RoomBooking.Api.Infrastructure.Time;

/// <summary>
/// Reads and writes <see cref="DateTime"/> values as office wall-clock time (ISO 8601).
/// <list type="bullet">
/// <item>No offset (<c>2026-12-14T10:00</c>): taken as office time, unchanged.</item>
/// <item><c>Z</c> or an offset (<c>2026-12-14T08:00Z</c>, <c>2026-12-14T10:00+02:00</c>): converted to office time.</item>
/// </list>
/// The default converters cannot do this: <see cref="DateTimeOffset"/> parsing assumes the
/// <em>server's</em> zone when no offset is sent, and <see cref="DateTime"/> parsing converts offsets
/// to the server's local time. Values are always written without an offset.
/// </summary>
public sealed class OfficeDateTimeJsonConverter(TimeZoneInfo officeTimeZone) : JsonConverter<DateTime>
{
    private const string OutputFormat = "yyyy-MM-dd'T'HH:mm:ss";

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // TryGetDateTime enforces ISO 8601 and tells us whether an offset was present through the Kind.
        if (reader.TokenType != JsonTokenType.String || !reader.TryGetDateTime(out var parsed))
        {
            throw new JsonException("Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00.");
        }

        if (parsed.Kind == DateTimeKind.Unspecified)
        {
            return parsed;
        }

        // An offset or Z was sent: re-read it as DateTimeOffset to keep the exact offset, then convert.
        reader.TryGetDateTimeOffset(out var instant);
        return OfficeTime.ToOffice(instant, officeTimeZone);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(OutputFormat, CultureInfo.InvariantCulture));
    }
}
