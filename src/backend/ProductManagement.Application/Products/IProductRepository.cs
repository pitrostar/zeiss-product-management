using ProductManagement.Domain.Products;

namespace ProductManagement.Application.Products;

public sealed record ProductForEdit(Product Product, string Version);

public interface IProductRepository
{
    Task<ProductResult<ProductDto>> CreateAsync(Product product, CancellationToken cancellationToken);
    Task<ProductDto?> GetAsync(int id, CancellationToken cancellationToken);
    Task<ProductForEdit?> LoadForEditAsync(int id, CancellationToken cancellationToken);
    Task<ProductResult<ProductDto>> SaveDetailsAsync(Product product, string expectedVersion, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
    Task<ProductResult<ProductDto>> AdjustStockAsync(int id, int delta, DateTimeOffset utcNow, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductDto>> ListAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductDto>> SearchAsync(string name, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductDto>> FilterAsync(StockRange range, CancellationToken cancellationToken);
}
