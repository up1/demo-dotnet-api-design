using System.Text.Json;
using System.Text.Json.Serialization;

namespace Parcels.Api.Shared.Models;

// JSON Schema "integer" includes 5.0, which the default converter rejects.
public sealed class WholeNumberConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number
            && reader.TryGetDecimal(out var value)
            && value == decimal.Truncate(value)
            && value is >= int.MinValue and <= int.MaxValue)
        {
            return (int)value;
        }

        throw new JsonException("A whole number is required.");
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value);
}
