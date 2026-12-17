using ProductManagement.Domain.Products;

namespace ProductManagement.Application.Products;

public sealed class ProductCommands(IProductRepository repository, TimeProvider clock)
{
    public async Task<ProductResult<ProductDto>> CreateAsync(CreateProduct input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (input.InitialStock < 0)
        {
            return ProductResult<ProductDto>.Invalid(new("InitialStock", "Initial stock cannot be negative."));
        }

        if (ProductValidation.Details(input.Name, input.Description, input.Price) is { } error)
        {
            return ProductResult<ProductDto>.Invalid(error);
        }

        var product = Product.Create(input.Name, input.Description, input.Price, input.InitialStock, clock.GetUtcNow());
        return await repository.CreateAsync(product, cancellationToken);
    }

    public async Task<ProductResult<ProductDto>> UpdateAsync(UpdateProduct input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var error = ProductValidation.Id(input.Id)
            ?? ProductValidation.Version(input.ExpectedVersion)
            ?? ProductValidation.Details(input.Name, input.Description, input.Price);
        if (error is not null)
        {
            return ProductResult<ProductDto>.Invalid(error);
        }

        var current = await repository.LoadForEditAsync(input.Id, cancellationToken);
        if (current is null)
        {
            return ProductResult<ProductDto>.Failure(ProductOutcome.NotFound);
        }

        // Even a normalized no-op must match the client's version at the read.
        if (current.Version != input.ExpectedVersion)
        {
            return ProductResult<ProductDto>.Failure(ProductOutcome.ConcurrencyConflict);
        }

        var product = current.Product;
        var before = (product.Name, product.Description, product.Price);
        product.UpdateDetails(input.Name, input.Description, input.Price, clock.GetUtcNow());
        if (before == (product.Name, product.Description, product.Price))
        {
            return ProductResult<ProductDto>.Success(ProductDto.From(product, current.Version));
        }

        return await repository.SaveDetailsAsync(product, input.ExpectedVersion, cancellationToken);
    }

    public async Task<ProductResult<int>> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ProductValidation.Id(id) is { } error)
        {
            return ProductResult<int>.Invalid(error);
        }

        return await repository.DeleteAsync(id, cancellationToken)
            ? ProductResult<int>.Success(id)
            : ProductResult<int>.Failure(ProductOutcome.NotFound);
    }

    public Task<ProductResult<ProductDto>> AddStockAsync(StockAdjustment input, CancellationToken cancellationToken) =>
        AdjustAsync(input, true, cancellationToken);

    public Task<ProductResult<ProductDto>> DecrementStockAsync(StockAdjustment input, CancellationToken cancellationToken) =>
        AdjustAsync(input, false, cancellationToken);

    private async Task<ProductResult<ProductDto>> AdjustAsync(StockAdjustment input, bool add, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ProductValidation.Id(input.Id) is { } error)
        {
            return ProductResult<ProductDto>.Invalid(error);
        }

        if (input.Quantity <= 0)
        {
            return ProductResult<ProductDto>.Invalid(new("Quantity", "Quantity must be positive."));
        }

        var delta = add ? input.Quantity : -input.Quantity;
        return await repository.AdjustStockAsync(input.Id, delta, clock.GetUtcNow(), cancellationToken);
    }
}
