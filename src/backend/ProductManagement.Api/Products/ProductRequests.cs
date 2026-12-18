using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProductManagement.Api.Products;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateProductRequest
{
    [Required] public string Name { get; init; } = null!;
    public string? Description { get; init; }
    [Required, JsonConverter(typeof(ExactPriceConverter))] public decimal? Price { get; init; }
    [Required] public int? Stock { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateProductRequest
{
    [Required] public string Name { get; init; } = null!;
    public string? Description { get; init; }
    [Required, JsonConverter(typeof(ExactPriceConverter))] public decimal? Price { get; init; }
    [Required] public string Version { get; init; } = null!;
}

internal sealed class ExactPriceConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // Decimal parsing can silently round sub-cent digits or underflow to zero.
        // Compare numeric values, not spelling, so equivalent trailing zeros are valid.
        if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDecimal(out var value)
            || !JsonElement.DeepEquals(JsonElement.ParseValue(ref reader), JsonSerializer.SerializeToElement(value)))
        {
            throw new JsonException();
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value);
}
