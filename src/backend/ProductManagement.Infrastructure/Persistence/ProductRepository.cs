using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProductManagement.Application.Products;
using ProductManagement.Domain.Products;

namespace ProductManagement.Infrastructure.Persistence;

public sealed class ProductRepository(ApplicationDbContext db, ILogger<ProductRepository> logger) : IProductRepository
{
    private const string RowVersion = "RowVersion";

    public async Task<ProductResult<ProductDto>> CreateAsync(Product product, CancellationToken cancellationToken)
    {
        var entry = db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Saved(product);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 11728 })
        {
            logger.LogError(exception, "Product identifier sequence exhausted (SQL error {ErrorNumber}).", 11728);
            return ProductResult<ProductDto>.Failure(ProductOutcome.IdentifierCapacityExhausted);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    public Task<ProductDto?> GetAsync(int id, CancellationToken cancellationToken) =>
        Project(db.Products.Where(p => p.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<ProductForEdit?> LoadForEditAsync(int id, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().Where(p => p.Id == id)
            .Select(p => new ProductForEdit(p, Convert.ToBase64String(EF.Property<byte[]>(p, RowVersion))))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<ProductResult<ProductDto>> SaveDetailsAsync(
        Product product, string expectedVersion, CancellationToken cancellationToken)
    {
        var entry = db.Products.Attach(product);
        try
        {
            entry.Property<byte[]>(RowVersion).OriginalValue = Convert.FromBase64String(expectedVersion);
            entry.Property(p => p.Name).IsModified = true;
            entry.Property(p => p.Description).IsModified = true;
            entry.Property(p => p.Price).IsModified = true;
            entry.Property(p => p.UpdatedAtUtc).IsModified = true;

            await db.SaveChangesAsync(cancellationToken);
            return Saved(product);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ProductResult<ProductDto>.Failure(ProductOutcome.ConcurrencyConflict);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Products.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<ProductResult<ProductDto>> AdjustStockAsync(
        int id, int delta, DateTimeOffset utcNow, CancellationToken cancellationToken)
    {
        if (delta is 0 or int.MinValue)
        {
            throw new ArgumentOutOfRangeException(nameof(delta));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var target = db.Products.Where(p => p.Id == id);
        var eligible = delta > 0
            ? target.Where(p => p.Stock <= int.MaxValue - delta)
            : target.Where(p => p.Stock >= -delta);

        var affected = await eligible.ExecuteUpdateAsync(setters => setters
            .SetProperty(p => p.Stock, p => p.Stock + delta)
            .SetProperty(p => p.UpdatedAtUtc, utcNow), cancellationToken);

        if (affected == 0)
        {
            var rejected = delta > 0 ? ProductOutcome.StockOverflow : ProductOutcome.InsufficientStock;
            var exists = await target.AnyAsync(cancellationToken);
            return ProductResult<ProductDto>.Failure(exists ? rejected : ProductOutcome.NotFound);
        }

        // Read our own write before releasing the lock; never consult the identity map.
        var updated = await Project(target).SingleAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ProductResult<ProductDto>.Success(updated);
    }

    public async Task<IReadOnlyList<ProductDto>> ListAsync(CancellationToken cancellationToken) =>
        await Project(db.Products).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductDto>> SearchAsync(string name, CancellationToken cancellationToken) =>
        await Project(db.Products.Where(p =>
            EF.Functions.Collate(p.Name, "Latin1_General_100_CI_AS_SC").Contains(name)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductDto>> FilterAsync(StockRange range, CancellationToken cancellationToken) =>
        await Project(db.Products.Where(p => p.Stock >= range.Minimum && p.Stock <= range.Maximum))
            .ToListAsync(cancellationToken);

    private static IQueryable<ProductDto> Project(IQueryable<Product> products) =>
        products.AsNoTracking().OrderBy(p => p.Id)
            .Select(p => new ProductDto(p.Id, p.Name, p.Description, p.Price, p.Stock, p.CreatedAtUtc,
                p.UpdatedAtUtc, Convert.ToBase64String(EF.Property<byte[]>(p, RowVersion))));

    private ProductResult<ProductDto> Saved(Product product)
    {
        var version = db.Entry(product).Property<byte[]>(RowVersion).CurrentValue!;
        return ProductResult<ProductDto>.Success(ProductDto.From(product, Convert.ToBase64String(version)));
    }
}
