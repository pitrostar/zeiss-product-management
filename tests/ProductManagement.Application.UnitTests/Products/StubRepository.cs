using ProductManagement.Application.Products;
using ProductManagement.Domain.Products;

namespace ProductManagement.Application.UnitTests.Products;

internal sealed class StubRepository : IProductRepository
{
    public Func<Product, ProductResult<ProductDto>> Create { get; set; } = _ => throw new InvalidOperationException();
    public Func<int, CancellationToken, ProductDto?> Get { get; set; } = (_, _) => throw new InvalidOperationException();
    public Func<int, ProductForEdit?> Load { get; set; } = _ => throw new InvalidOperationException();
    public Func<Product, string, ProductResult<ProductDto>> Save { get; set; } = (_, _) => throw new InvalidOperationException();
    public Func<int, bool> Delete { get; set; } = _ => throw new InvalidOperationException();
    public Func<int, int, DateTimeOffset, ProductResult<ProductDto>> Adjust { get; set; } = (_, _, _) => throw new InvalidOperationException();
    public Func<CancellationToken, IReadOnlyList<ProductDto>> List { get; set; } = _ => throw new InvalidOperationException();
    public Func<string, IReadOnlyList<ProductDto>> Search { get; set; } = _ => throw new InvalidOperationException();
    public Func<StockRange, IReadOnlyList<ProductDto>> Filter { get; set; } = _ => throw new InvalidOperationException();

    public Task<ProductResult<ProductDto>> CreateAsync(Product product, CancellationToken cancellationToken) =>
        Task.FromResult(Create(product));

    public Task<ProductDto?> GetAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Get(id, cancellationToken));

    public Task<ProductForEdit?> LoadForEditAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Load(id));

    public Task<ProductResult<ProductDto>> SaveDetailsAsync(Product product, string expectedVersion, CancellationToken cancellationToken) =>
        Task.FromResult(Save(product, expectedVersion));

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(Delete(id));

    public Task<ProductResult<ProductDto>> AdjustStockAsync(int id, int delta, DateTimeOffset utcNow, CancellationToken cancellationToken) =>
        Task.FromResult(Adjust(id, delta, utcNow));

    public Task<IReadOnlyList<ProductDto>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult(List(cancellationToken));

    public Task<IReadOnlyList<ProductDto>> SearchAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(Search(name));

    public Task<IReadOnlyList<ProductDto>> FilterAsync(StockRange range, CancellationToken cancellationToken) =>
        Task.FromResult(Filter(range));
}
