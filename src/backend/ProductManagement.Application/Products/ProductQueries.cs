namespace ProductManagement.Application.Products;

public sealed class ProductQueries(IProductRepository repository)
{
    public async Task<ProductResult<ProductDto>> GetAsync(int id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ProductValidation.Id(id) is { } error)
        {
            return ProductResult<ProductDto>.Invalid(error);
        }

        var product = await repository.GetAsync(id, cancellationToken);
        return product is null
            ? ProductResult<ProductDto>.Failure(ProductOutcome.NotFound)
            : ProductResult<ProductDto>.Success(product);
    }

    public Task<IReadOnlyList<ProductDto>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);

    public async Task<ProductResult<IReadOnlyList<ProductDto>>> SearchAsync(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var term = name?.Trim();
        if (term is null || term.Length > 150)
        {
            return ProductResult<IReadOnlyList<ProductDto>>.Invalid(new("Name", "Provide search text of at most 150 characters."));
        }

        return ProductResult<IReadOnlyList<ProductDto>>.Success(
            term.Length == 0 ? [] : await repository.SearchAsync(term, cancellationToken));
    }

    public async Task<ProductResult<IReadOnlyList<ProductDto>>> FilterAsync(StockRange range, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (range.Minimum < 0)
        {
            return ProductResult<IReadOnlyList<ProductDto>>.Invalid(new("Minimum", "Minimum cannot be negative."));
        }

        if (range.Maximum < range.Minimum)
        {
            return ProductResult<IReadOnlyList<ProductDto>>.Invalid(new("Maximum", "Maximum must be at least the minimum."));
        }

        return ProductResult<IReadOnlyList<ProductDto>>.Success(await repository.FilterAsync(range, cancellationToken));
    }
}
