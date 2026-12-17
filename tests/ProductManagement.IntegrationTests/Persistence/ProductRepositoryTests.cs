using System.Data.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ProductManagement.Application.Products;
using ProductManagement.Infrastructure.Persistence;

namespace ProductManagement.IntegrationTests.Persistence;

[Collection<SqlServerCollection>]
public sealed class ProductRepositoryTests(SqlServerFixture server)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly DbContextOptions<ApplicationDbContext> _options = server.NewDatabase();
    private readonly TestClock _clock = new();

    [Fact(Timeout = 60000)]
    public async Task CompositionRoot_ResolvesScopedUseCasesAgainstIsolatedDatabase()
    {
        await using var db = await InitializeAsync();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", db.Database.GetConnectionString()));
        await using var writer = factory.Services.CreateAsyncScope();
        await using var reader = factory.Services.CreateAsyncScope();
        var commands = writer.ServiceProvider.GetRequiredService<ProductCommands>();
        var queries = reader.ServiceProvider.GetRequiredService<ProductQueries>();
        Assert.Equal(db.Database.GetDbConnection().Database,
            writer.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection().Database);

        var created = Success(await commands.CreateAsync(new("Lens", null, 2, 1), Token));

        Assert.Same(TimeProvider.System, writer.ServiceProvider.GetRequiredService<TimeProvider>());
        Assert.NotSame(writer.ServiceProvider.GetRequiredService<IProductRepository>(),
            reader.ServiceProvider.GetRequiredService<IProductRepository>());
        Assert.Equal(created, Success(await queries.GetAsync(created.Id, Token)));
    }

    [Fact(Timeout = 60000)]
    public async Task CrudAsync_UsesGeneratedIdsAndRejectsStaleEditsIncludingNoOps()
    {
        await using var db = await InitializeAsync();
        var commands = Commands(db);
        var queries = new ProductQueries(Repository(db));
        Assert.Empty(await queries.GetAllAsync(Token));

        var first = Success(await commands.CreateAsync(new(" Lens ", " a ", 20, 7), Token));
        var second = Success(await commands.CreateAsync(new("Lens", null, 0, 0), Token));
        Assert.InRange(first.Id, 100000, 999999);
        Assert.True(second.Id > first.Id);
        Assert.Equal(8, Convert.FromBase64String(first.Version).Length);
        Assert.Equal(new[] { first, second }, await queries.GetAllAsync(Token));
        Assert.Equal(first, Success(await queries.GetAsync(first.Id, Token)));

        _clock.Advance();
        var edit = new UpdateProduct(first.Id, " Frame ", " new ", 5.25m, first.Version);
        var updated = Success(await commands.UpdateAsync(edit, Token));
        Assert.NotEqual(first.Version, updated.Version);
        Assert.Equal(first with
        {
            Name = "Frame",
            Description = "new",
            Price = 5.25m,
            UpdatedAtUtc = _clock.GetUtcNow(),
            Version = updated.Version
        }, updated);

        _clock.Advance();
        Assert.Equal(ProductOutcome.ConcurrencyConflict, (await commands.UpdateAsync(edit, Token)).Outcome);
        Assert.Equal(ProductOutcome.ConcurrencyConflict, (await commands.UpdateAsync(edit with { Price = 10 }, Token)).Outcome);
        Assert.Equal(updated, Success(await commands.UpdateAsync(edit with { ExpectedVersion = updated.Version }, Token)));
        Assert.Equal(updated, Success(await queries.GetAsync(first.Id, Token)));

        Assert.Equal(ProductOutcome.Success, (await commands.DeleteAsync(first.Id, Token)).Outcome);
        Assert.False(await db.Products.AnyAsync(p => p.Id == first.Id, Token));
        Assert.Equal(ProductOutcome.NotFound, (await commands.DeleteAsync(first.Id, Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await commands.UpdateAsync(edit, Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await queries.GetAsync(first.Id, Token)).Outcome);
        var replacement = Success(await commands.CreateAsync(new("Frame", null, 1, 0), Token));
        Assert.True(replacement.Id > second.Id);
    }

    [Fact(Timeout = 60000)]
    public async Task CreateAsync_ExhaustedSequence_ReturnsCapacityFailureWithoutInserting()
    {
        await using var db = await InitializeAsync();
        await db.Database.ExecuteSqlRawAsync("ALTER SEQUENCE dbo.ProductIdSequence RESTART WITH 999999", Token);
        var commands = Commands(db);
        var input = new CreateProduct("Last", null, 1, 0);
        var last = Success(await commands.CreateAsync(input, Token));

        var result = await commands.CreateAsync(input, Token);

        Assert.Equal(999999, last.Id);
        Assert.Equal(ProductOutcome.IdentifierCapacityExhausted, result.Outcome);
        Assert.Null(result.Value);
        Assert.Equal(last, Assert.Single(await Repository(db).ListAsync(Token)));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact(Timeout = 60000)]
    public async Task QueriesAsync_MatchLiteralSubstringsAndInclusiveStockInIdOrder()
    {
        await using var db = await InitializeAsync();
        var commands = Commands(db);
        var queries = new ProductQueries(Repository(db));
        // Make the test fail if the query falls back to the column's case sensitivity.
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE dbo.Products ALTER COLUMN Name nvarchar(150) COLLATE Latin1_General_100_CS_AS_SC NOT NULL", Token);
        var first = Success(await commands.CreateAsync(new(@"LENS%_[a]\", null, 1, 5), Token));
        var second = Success(await commands.CreateAsync(new("New lens", null, 1, 0), Token));
        var third = Success(await commands.CreateAsync(new("Other", null, 1, 6), Token));

        Assert.Equal(new[] { first, second }, (await queries.SearchAsync(" eNs ", Token)).Value);
        foreach (var literal in new[] { "%", "_", "[", "[a]", @"\", @"%_[a]\" })
        {
            Assert.Equal(new[] { first }, (await queries.SearchAsync(literal, Token)).Value);
        }

        Assert.Empty((await queries.SearchAsync("missing", Token)).Value!);
        Assert.Equal(new[] { first, second }, (await queries.FilterAsync(new(0, 5), Token)).Value);
        Assert.Equal(new[] { second }, (await queries.FilterAsync(new(0, 0), Token)).Value);
        Assert.Equal(new[] { first, third }, (await queries.FilterAsync(new(5, 6), Token)).Value);
        Assert.Empty((await queries.FilterAsync(new(7, 9), Token)).Value!);
    }

    [Fact(Timeout = 60000)]
    public async Task AdjustStockAsync_RefreshesVersionAndTimestampOnlyOnSuccess()
    {
        await using var db = await InitializeAsync();
        var commands = Commands(db);
        var repository = Repository(db);
        var created = Success(await commands.CreateAsync(new("Lens", null, 1, 0), Token));
        var adjustment = new StockAdjustment(created.Id, int.MaxValue);
        _clock.Advance();
        var full = Success(await commands.AddStockAsync(adjustment, Token));
        Assert.NotEqual(created.Version, full.Version);
        Assert.Equal(created with { Stock = int.MaxValue, UpdatedAtUtc = _clock.GetUtcNow(), Version = full.Version }, full);
        _clock.Advance();
        Assert.Equal(ProductOutcome.StockOverflow, (await commands.AddStockAsync(adjustment, Token)).Outcome);
        Assert.Equal(full, await repository.GetAsync(created.Id, Token));

        var zero = Success(await commands.DecrementStockAsync(adjustment, Token));
        Assert.NotEqual(full.Version, zero.Version);
        Assert.Equal(created with { UpdatedAtUtc = _clock.GetUtcNow(), Version = zero.Version }, zero);
        _clock.Advance();
        Assert.Equal(ProductOutcome.InsufficientStock, (await commands.DecrementStockAsync(adjustment, Token)).Outcome);
        Assert.Equal(zero, await repository.GetAsync(created.Id, Token));
        await commands.DeleteAsync(created.Id, Token);
        Assert.Equal(ProductOutcome.NotFound, (await commands.AddStockAsync(adjustment, Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await commands.DecrementStockAsync(adjustment, Token)).Outcome);
    }

    [Fact(Timeout = 60000)]
    public async Task AdjustStockAsync_ReadBackFails_RollsBackAndPropagatesFailure()
    {
        await using var db = await InitializeAsync();
        var original = Success(await Commands(db).CreateAsync(new("Lens", null, 1, 10), Token));
        var failure = new InvalidOperationException("Read-back failed.");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>(_options)
            .AddInterceptors(new FailReadBack(failure)).Options;
        await using var writer = new ApplicationDbContext(options);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Commands(writer).AddStockAsync(new(original.Id, 1), Token));

        Assert.Same(failure, thrown);
        Assert.Equal(original, await Repository(db).GetAsync(original.Id, Token));
    }

    [Fact(Timeout = 60000)]
    public async Task SaveDetailsAsync_StockChangesBetweenLoadAndSave_RejectsEdit()
    {
        await using var editor = await InitializeAsync();
        var repository = Repository(editor);
        var original = Success(await Commands(editor).CreateAsync(new("Lens", null, 1, 10), Token));
        var edit = await repository.LoadForEditAsync(original.Id, Token);
        Assert.NotNull(edit);
        edit.Product.UpdateDetails("Stale", null, 5, _clock.GetUtcNow());
        await using var writer = new ApplicationDbContext(_options);
        var adjusted = Success(await Commands(writer).AddStockAsync(new(original.Id, 2), Token));

        var result = await repository.SaveDetailsAsync(edit.Product, edit.Version, Token);

        Assert.Equal(ProductOutcome.ConcurrencyConflict, result.Outcome);
        Assert.Equal(12, adjusted.Stock);
        Assert.Equal(adjusted, await repository.GetAsync(original.Id, Token));
    }

    [Fact(Timeout = 60000)]
    public async Task ConcurrentEditAndAdjustment_PreserveStockRegardlessOfWriteOrder()
    {
        await using var db = await InitializeAsync();
        var original = Success(await Commands(db).CreateAsync(new("Lens", null, 1, 10), Token));
        await using var editor = new ApplicationDbContext(_options);
        await using var writer = new ApplicationDbContext(_options);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<ProductResult<ProductDto>> EditAsync()
        {
            await start.Task.WaitAsync(Token);
            return await Commands(editor).UpdateAsync(new(original.Id, "New", null, 1, original.Version), Token);
        }

        async Task<ProductResult<ProductDto>> AdjustAsync()
        {
            await start.Task.WaitAsync(Token);
            return await Commands(writer).DecrementStockAsync(new(original.Id, 1), Token);
        }

        var edit = EditAsync();
        var adjustment = AdjustAsync();
        start.SetResult();
        await Task.WhenAll(edit, adjustment);

        var outcome = (await edit).Outcome;
        Assert.True(outcome is ProductOutcome.Success or ProductOutcome.ConcurrencyConflict);
        var adjusted = Success(await adjustment);
        Assert.Equal(9, adjusted.Stock);
        Assert.Equal(outcome == ProductOutcome.Success ? "New" : "Lens", adjusted.Name);
        Assert.Equal(adjusted, await Repository(db).GetAsync(original.Id, Token));
    }

    [Theory(Timeout = 120000)]
    [InlineData(10, -1, 20, 10, ProductOutcome.InsufficientStock)]
    [InlineData(10, 1, 100, 100, ProductOutcome.StockOverflow)]
    [InlineData(int.MaxValue - 3, 1, 12, 3, ProductOutcome.StockOverflow)]
    public async Task AdjustStockAsync_CompetingWriters_ReturnEachCommittedBalanceOnce(
        int initial, int delta, int requests, int expectedSuccess, ProductOutcome rejection)
    {
        await using var db = await InitializeAsync();
        var original = Success(await Commands(db).CreateAsync(new("Lens", null, 1, initial), Token));
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var slots = new SemaphoreSlim(20);

        async Task<ProductResult<ProductDto>> AdjustAsync()
        {
            await using var writer = new ApplicationDbContext(_options);
            await start.Task.WaitAsync(Token);
            await slots.WaitAsync(Token);
            try
            {
                var adjustment = new StockAdjustment(original.Id, 1);
                return delta > 0
                    ? await Commands(writer).AddStockAsync(adjustment, Token)
                    : await Commands(writer).DecrementStockAsync(adjustment, Token);
            }
            finally
            {
                slots.Release();
            }
        }

        var writers = Enumerable.Range(0, requests).Select(_ => AdjustAsync()).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(writers);

        var applied = results.Where(r => r.Outcome == ProductOutcome.Success).Select(Success).ToArray();
        Assert.Equal(expectedSuccess, applied.Length);
        Assert.Equal(requests - expectedSuccess, results.Count(r => r.Outcome == rejection));
        Assert.Equal(expectedSuccess, applied.Select(p => p.Version).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, expectedSuccess).Select(i => initial + delta * i).Order(),
            applied.Select(p => p.Stock).Order());
        var final = await Repository(db).GetAsync(original.Id, Token);
        Assert.NotNull(final);
        Assert.Equal(initial + delta * expectedSuccess, final.Stock);
        Assert.Contains(final, applied);
    }

    private async Task<ApplicationDbContext> InitializeAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync(Token);
        await db.Products.ExecuteDeleteAsync(Token);
        return new ApplicationDbContext(_options);
    }

    private static ProductDto Success(ProductResult<ProductDto> result)
    {
        Assert.Equal(ProductOutcome.Success, result.Outcome);
        Assert.NotNull(result.Value);
        return result.Value;
    }

    private static ProductRepository Repository(ApplicationDbContext db) =>
        new(db, NullLogger<ProductRepository>.Instance);

    private ProductCommands Commands(ApplicationDbContext db) => new(Repository(db), _clock);

    private sealed class FailReadBack(Exception failure) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Assert.NotNull(command.Transaction);
            throw failure;
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance() => _now = _now.AddMinutes(1);
    }
}
