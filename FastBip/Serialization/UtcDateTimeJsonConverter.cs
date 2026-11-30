using System.Text.Json;
using System.Text.Json.Serialization;

namespace FastBip.Serialization;

/// <summary>
/// Every timestamp in the database is UTC, but SQL Server and SQLite hand back
/// <see cref="DateTimeKind.Unspecified"/>, which serialises without a "Z" and
/// makes browsers read the value as local time (a "3 min ago" order appeared as
/// "1 h 3 min ago" in UTC+1). Writing it as UTC keeps client clocks honest.
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetDateTime();

        return value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value;
    }

    public override void Write(
        Utf8JsonWriter writer,
        DateTime value,
        JsonSerializerOptions options)
    {
        var utc = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();

        writer.WriteStringValue(utc);
    }
}
