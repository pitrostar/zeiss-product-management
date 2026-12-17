using ProductManagement.Domain.Products;

namespace ProductManagement.Application.Products;

public sealed record CreateProduct(string Name, string? Description, decimal Price, int InitialStock);

public sealed record UpdateProduct(int Id, string Name, string? Description, decimal Price, string ExpectedVersion);

public sealed record StockAdjustment(int Id, int Quantity);

public sealed record StockRange(int Minimum, int Maximum);

public sealed record ProductDto(
    int Id,
    string Name,
    string? Description,
    decimal Price,
    int Stock,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc,
    string Version)
{
    public static ProductDto From(Product product, string version) =>
        new(product.Id, product.Name, product.Description, product.Price, product.Stock,
            product.CreatedAtUtc, product.UpdatedAtUtc, version);
}
