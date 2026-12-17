using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ProductManagement.Api.Products;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateProductRequest
{
    [Required] public string Name { get; init; } = null!;
    public string? Description { get; init; }
    [Required] public decimal? Price { get; init; }
    [Required] public int? Stock { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateProductRequest
{
    [Required] public string Name { get; init; } = null!;
    public string? Description { get; init; }
    [Required] public decimal? Price { get; init; }
    [Required] public string Version { get; init; } = null!;
}
