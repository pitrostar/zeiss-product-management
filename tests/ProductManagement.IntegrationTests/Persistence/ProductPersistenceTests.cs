using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Domain.Products;
using ProductManagement.Infrastructure.Persistence;

namespace ProductManagement.IntegrationTests.Persistence;

[Collection<SqlServerCollection>]
public sealed class ProductPersistenceTests(SqlServerFixture server)
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly DbContextOptions<ApplicationDbContext> _options = server.NewDatabase();

    [Fact(Timeout = 60000)]
    public async Task MigrateAsync_EmptyDatabase_SeedsOnceAndRespectsDeletions()
    {
        await using var db = new ApplicationDbContext(_options);
        (string Name, decimal Price, int Stock)[] expected =
        [
            ("Precision Optical Lens", 249.99m, 25),
            ("Industrial Microscope", 1499m, 8),
            ("Digital Imaging Sensor", 399.50m, 15),
            ("Optical Calibration Kit", 189m, 12),
            ("Protective Lens Filter", 49.99m, 100),
            ("Inspection Camera", 899m, 5),
            ("Laboratory Objective Lens", 599m, 0),
            ("Optical Cleaning Kit", 24.99m, 150)
        ];

        await db.Database.MigrateAsync(Token);
        var products = await db.Products.OrderBy(p => p.Id).ToListAsync(Token);
        await db.Database.MigrateAsync(Token);

        Assert.Contains("20261217200459_InitialCreate", await db.Database.GetAppliedMigrationsAsync(Token));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Token));
        Assert.Equal(expected.OrderBy(p => p.Name, StringComparer.Ordinal),
            products.Select(p => (p.Name, p.Price, p.Stock)).OrderBy(p => p.Name, StringComparer.Ordinal));
        Assert.Equal(Enumerable.Range(100000, 8), products.Select(p => p.Id));
        Assert.All(products, product =>
        {
            Assert.False(string.IsNullOrWhiteSpace(product.Description));
            Assert.Equal(Created, product.CreatedAtUtc);
            Assert.Null(product.UpdatedAtUtc);
        });
        Assert.Equal(8, await db.Products.CountAsync(Token));

        db.Remove(products[0]);
        await db.SaveChangesAsync(Token);
        await db.Database.MigrateAsync(Token);
        Assert.Equal(7, await db.Products.CountAsync(Token));
        var replacement = Product.Create(products[0].Name, null, 0, 0, Created);
        db.Add(replacement);
        await db.SaveChangesAsync(Token);
        Assert.True(replacement.Id > products[^1].Id);
    }

    [Fact(Timeout = 60000)]
    public async Task SaveChangesAsync_NewProducts_AssignsIdsAndPreservesPrecision()
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync(Token);
        var products = new[] { 0m, 1.230m, 9_999_999_999_999_999.99m }
            .Select(price => Product.Create("Lens", null, price, 0, Created)).ToArray();
        db.AddRange(products);
        Assert.All(products, product => Assert.Equal(0, product.Id));

        await db.SaveChangesAsync(Token);

        await using var reader = new ApplicationDbContext(_options);
        foreach (var product in products)
        {
            Assert.InRange(product.Id, 100000, 999999);
            var stored = await reader.Products.SingleAsync(p => p.Id == product.Id, Token);
            Assert.Equal(product.Price, stored.Price);
            Assert.Equal(product.Name, stored.Name);
            Assert.Null(stored.Description);
            Assert.Equal(Created, stored.CreatedAtUtc);
            Assert.Equal(0, stored.Stock);
        }
    }

    [Fact(Timeout = 60000)]
    public async Task SaveChangesAsync_ConcurrentContexts_ReturnsDistinctPersistedIds()
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync(Token);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<int> InsertAsync()
        {
            await using var writer = new ApplicationDbContext(_options);
            var product = Product.Create("Concurrent", null, 1, 1, Created);
            writer.Add(product);
            await start.Task.WaitAsync(Token);
            await writer.SaveChangesAsync(Token);
            return product.Id;
        }

        var writers = Enumerable.Range(0, 16).Select(_ => InsertAsync()).ToArray();
        start.SetResult();
        var ids = await Task.WhenAll(writers);

        Assert.Equal(16, ids.Distinct().Count());
        Assert.All(ids, id => Assert.InRange(id, 100000, 999999));
        var stored = await db.Products.Where(p => p.Name == "Concurrent").Select(p => p.Id).ToListAsync(Token);
        Assert.Equal(ids.Order(), stored.Order());
    }

    [Theory(Timeout = 60000)]
    [InlineData(99999, 0, 0, "CK_Products_Id")]
    [InlineData(1000000, 0, 0, "CK_Products_Id")]
    [InlineData(200000, -1, 0, "CK_Products_Stock")]
    [InlineData(200000, 0, -1, "CK_Products_Price")]
    public async Task Insert_InvalidValues_ViolatesCheckConstraint(int id, int stock, int price, string constraint)
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync(Token);

        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
            $"INSERT dbo.Products (Id, Name, Stock, Price, CreatedAtUtc) VALUES ({id}, N'Invalid', {stock}, {price}, {Created})",
            Token));

        Assert.Equal(547, error.Number);
        Assert.Contains(constraint, error.Message);
        Assert.Equal(8, await db.Products.CountAsync(Token));
    }

    [Fact(Timeout = 60000)]
    public async Task SaveChangesAsync_StaleEdit_RejectsOverwriteAfterRowVersionChanges()
    {
        await using var first = new ApplicationDbContext(_options);
        await first.Database.MigrateAsync(Token);
        await using var second = new ApplicationDbContext(_options);
        var product = await first.Products.OrderBy(p => p.Id).FirstAsync(Token);
        var stale = await second.Products.SingleAsync(p => p.Id == product.Id, Token);
        var version = first.Entry(product).Property<byte[]>("RowVersion");
        var original = version.CurrentValue;
        product.UpdateDetails("Winner", null, 2, Created.AddHours(1));
        stale.UpdateDetails("Stale", null, 3, Created.AddHours(2));

        await first.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Token));

        Assert.NotEqual(original, version.CurrentValue);
        await second.Entry(stale).ReloadAsync(Token);
        Assert.Equal("Winner", stale.Name);
        Assert.Equal(Created.AddHours(1), stale.UpdatedAtUtc);
    }

    [Fact(Timeout = 60000)]
    public async Task SaveChangesAsync_SequenceExhausted_PreservesSqlErrorAndDoesNotWrap()
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync(Token);
        await db.Database.ExecuteSqlRawAsync("ALTER SEQUENCE dbo.ProductIdSequence RESTART WITH 999999", Token);
        var last = Product.Create("Last", null, 1, 1, Created);
        db.Add(last);
        await db.SaveChangesAsync(Token);
        db.Add(Product.Create("Over capacity", null, 1, 1, Created));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));

        Assert.Equal(999999, last.Id);
        Assert.Equal(11728, Assert.IsType<SqlException>(error.InnerException).Number);
        Assert.Equal(9, await db.Products.CountAsync(Token));
        Assert.False(await db.Products.AnyAsync(p => p.Name == "Over capacity", Token));
    }
}
