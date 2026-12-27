using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StrideKit.Application.DTOs.Requests.Runs
{
    public sealed class RunTimestampConverter : JsonConverter<DateTimeOffset>
    {
        public const string Error = "Use an ISO 8601 timestamp with Z or an explicit offset, e.g. 2026-01-12T07:00:00-06:00.";

        private static readonly string[] Formats =
        [
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
            "yyyy-MM-dd'T'HH:mmzzz", "yyyy-MM-dd'T'HH:mm'Z'"
        ];

        public static bool TryParse(string? value, out DateTimeOffset timestamp) =>
            DateTimeOffset.TryParseExact(value, Formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out timestamp);

        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String || !TryParse(reader.GetString(), out var timestamp))
                throw new JsonException(Error);

            return timestamp;
        }

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value);
    }
}
