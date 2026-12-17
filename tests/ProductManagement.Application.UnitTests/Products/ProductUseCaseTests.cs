using ProductManagement.Application.Products;
using ProductManagement.Domain.Products;

namespace ProductManagement.Application.UnitTests.Products;

public sealed class ProductUseCaseTests
{
    private const int Id = 123456;
    private const string Version = "AAAAAAAAAAE=";
    private const string NextVersion = "AAAAAAAAAAI=";
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(1);
    private static readonly ProductDto Stored = new(Id, "Lens", null, 2, 5, DateTimeOffset.UnixEpoch, null, Version);
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly StubRepository _repository = new();
    private ProductCommands Commands => new(_repository, new FixedClock());
    private ProductQueries Queries => new(_repository);

    [Fact]
    public async Task CreateAsync_NormalizesTransientProductAndReturnsAllocatedId()
    {
        _repository.Create = product =>
        {
            Assert.Equal(0, product.Id);
            Assert.Equal("Lens", product.Name);
            Assert.Null(product.Description);
            Assert.Equal(2, product.Price);
            Assert.Equal(5, product.Stock);
            Assert.Equal(Now, product.CreatedAtUtc);
            Assert.Null(product.UpdatedAtUtc);
            return ProductResult<ProductDto>.Success(Stored with { CreatedAtUtc = Now });
        };

        var result = await Commands.CreateAsync(new(" Lens ", " ", 2, 5), Token);

        Assert.Equal(ProductOutcome.Success, result.Outcome);
        Assert.Equal(Stored with { CreatedAtUtc = Now }, result.Value);
    }

    [Fact]
    public async Task CreateAsync_CapacityExhausted_DoesNotReturnTransientProduct()
    {
        _repository.Create = _ => ProductResult<ProductDto>.Failure(ProductOutcome.IdentifierCapacityExhausted);

        var result = await Commands.CreateAsync(new("Lens", null, 2, 5), Token);

        Assert.Equal(ProductOutcome.IdentifierCapacityExhausted, result.Outcome);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task InvalidDetails_ReturnFieldErrorsBeforePersistence()
    {
        Invalid("Name", await Commands.CreateAsync(new(" ", null, 0, 0), Token));
        Invalid("InitialStock", await Commands.CreateAsync(new("Lens", null, 0, -1), Token));
        Invalid("Price", await Commands.CreateAsync(new("Lens", null, 1.001m, 0), Token));
        Invalid("Name", await Commands.UpdateAsync(new(Id, new string('x', 151), null, 1, Version), Token));
        Invalid("Description", await Commands.UpdateAsync(new(Id, "Lens", new string('x', 1001), 1, Version), Token));
        Invalid("Price", await Commands.UpdateAsync(new(Id, "Lens", null, -1, Version), Token));
    }

    [Theory]
    [InlineData(99999)]
    [InlineData(1000000)]
    public async Task InvalidIds_AreRejectedAcrossOperations(int id)
    {
        Invalid("Id", await Queries.GetAsync(id, Token));
        Invalid("Id", await Commands.UpdateAsync(new(id, "Lens", null, 1, Version), Token));
        Invalid("Id", await Commands.DeleteAsync(id, Token));
        Invalid("Id", await Commands.AddStockAsync(new(id, 1), Token));
        Invalid("Id", await Commands.DecrementStockAsync(new(id, 1), Token));
    }

    [Fact]
    public async Task Reads_ReturnCurrentProductNotFoundOrEmptyCollection()
    {
        _repository.Get = (id, _) => id == Id ? Stored : null;
        _repository.List = _ => [];

        Assert.Equal(Stored, (await Queries.GetAsync(Id, Token)).Value);
        Assert.Equal(ProductOutcome.NotFound, (await Queries.GetAsync(100000, Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await Queries.GetAsync(999999, Token)).Outcome);
        Assert.Empty(await Queries.GetAllAsync(Token));
    }

    [Fact]
    public async Task UpdateAsync_ChangesOnlyNormalizedDetailsAndUpdateTime()
    {
        _repository.Load = _ => Current();
        _repository.Save = (product, version) =>
        {
            Assert.Equal(Version, version);
            return ProductResult<ProductDto>.Success(ProductDto.From(product, NextVersion) with { Id = Id });
        };

        var result = await Commands.UpdateAsync(new(Id, " New ", " Text ", 4, Version), Token);

        Assert.Equal(Stored with
        {
            Name = "New",
            Description = "Text",
            Price = 4,
            UpdatedAtUtc = Now,
            Version = NextVersion
        }, result.Value);
    }

    [Fact]
    public async Task UpdateAsync_EquivalentDetails_ChecksVersionWithoutWriting()
    {
        _repository.Load = _ => Current();
        var input = new UpdateProduct(Id, " Lens ", " ", 2, Version);

        var current = await Commands.UpdateAsync(input, Token);
        var stale = await Commands.UpdateAsync(input with { ExpectedVersion = NextVersion }, Token);

        Assert.Equal(ProductOutcome.Success, current.Outcome);
        Assert.NotNull(current.Value);
        Assert.Null(current.Value.UpdatedAtUtc);
        Assert.Equal(Version, current.Value.Version);
        Assert.Equal(ProductOutcome.ConcurrencyConflict, stale.Outcome);
    }

    [Fact]
    public async Task UpdateAsync_MissingOrChangedDuringSave_ReturnsDistinctFailures()
    {
        var input = new UpdateProduct(Id, "New", null, 1, Version);
        _repository.Load = _ => null;
        Assert.Equal(ProductOutcome.NotFound, (await Commands.UpdateAsync(input, Token)).Outcome);

        _repository.Load = _ => Current();
        _repository.Save = (_, _) => ProductResult<ProductDto>.Failure(ProductOutcome.ConcurrencyConflict);
        Assert.Equal(ProductOutcome.ConcurrencyConflict, (await Commands.UpdateAsync(input, Token)).Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("!!!!!!!!!!!!")]
    [InlineData("AQID")]
    [InlineData("AAAAAAAAAAAA")]
    [InlineData("AAAAAAAAAAB=")]
    public async Task UpdateAsync_NonCanonicalOrWrongLengthVersion_IsInvalid(string? version)
    {
        Invalid("ExpectedVersion", await Commands.UpdateAsync(new(Id, "Lens", null, 1, version!), Token));
    }

    [Fact]
    public async Task DeleteAsync_ReturnsDeletedIdOrNotFound()
    {
        _repository.Delete = id => id == Id;

        var deleted = await Commands.DeleteAsync(Id, Token);
        var missing = await Commands.DeleteAsync(Id + 1, Token);

        Assert.Equal(ProductOutcome.Success, deleted.Outcome);
        Assert.Equal(Id, deleted.Value);
        Assert.Equal(ProductOutcome.NotFound, missing.Outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task AdjustAsync_NonPositiveQuantity_IsInvalid(int quantity)
    {
        Invalid("Quantity", await Commands.AddStockAsync(new(Id, quantity), Token));
        Invalid("Quantity", await Commands.DecrementStockAsync(new(Id, quantity), Token));
    }

    [Fact]
    public async Task AdjustAsync_SendsSignedDeltaAndReturnsCommittedSnapshot()
    {
        _repository.Adjust = (id, delta, time) => ProductResult<ProductDto>.Success(
            Stored with { Id = id, Stock = Stored.Stock + delta, UpdatedAtUtc = time, Version = NextVersion });

        var added = await Commands.AddStockAsync(new(Id, 2), Token);
        var removed = await Commands.DecrementStockAsync(new(Id, 5), Token);

        Assert.Equal(Stored with { Stock = 7, UpdatedAtUtc = Now, Version = NextVersion }, added.Value);
        Assert.Equal(Stored with { Stock = 0, UpdatedAtUtc = Now, Version = NextVersion }, removed.Value);
    }

    [Fact]
    public async Task AdjustAsync_PropagatesBoundaryAndMissingFailures()
    {
        _repository.Adjust = (id, delta, _) => ProductResult<ProductDto>.Failure(id != Id
            ? ProductOutcome.NotFound
            : delta > 0 ? ProductOutcome.StockOverflow : ProductOutcome.InsufficientStock);

        Assert.Equal(ProductOutcome.StockOverflow, (await Commands.AddStockAsync(new(Id, int.MaxValue), Token)).Outcome);
        Assert.Equal(ProductOutcome.InsufficientStock, (await Commands.DecrementStockAsync(new(Id, 6), Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await Commands.DecrementStockAsync(new(Id + 1, 1), Token)).Outcome);
        Assert.Equal(ProductOutcome.NotFound, (await Commands.AddStockAsync(new(Id + 1, 1), Token)).Outcome);
    }

    [Fact]
    public async Task SearchAsync_ValidatesAndTrimsLiteralText()
    {
        Invalid("Name", await Queries.SearchAsync(null!, Token));
        Invalid("Name", await Queries.SearchAsync(new string('x', 151), Token));
        Assert.Empty((await Queries.SearchAsync("  ", Token)).Value!);
        _repository.Search = name => name == "e%s" ? [Stored] : [];

        var result = await Queries.SearchAsync(" e%s ", Token);

        Assert.Equal(Stored, Assert.Single(result.Value!));
    }

    [Fact]
    public async Task FilterAsync_RequiresOrderedNonNegativeBoundsAndAllowsEquality()
    {
        Invalid("Minimum", await Queries.FilterAsync(new(-1, 5), Token));
        Invalid("Maximum", await Queries.FilterAsync(new(0, -1), Token));
        Invalid("Maximum", await Queries.FilterAsync(new(2, 1), Token));
        _repository.Filter = range => range == new StockRange(5, 5) ? [Stored] : [];

        Assert.Equal(Stored, Assert.Single((await Queries.FilterAsync(new(5, 5), Token)).Value!));
    }

    [Fact]
    public async Task Cancellation_PropagatesToRepositoryAndCaller()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _repository.Get = (_, token) =>
        {
            source.Cancel();
            token.ThrowIfCancellationRequested();
            return Stored;
        };

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Queries.GetAsync(Id, source.Token));

        Assert.Equal(source.Token, exception.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Commands.AddStockAsync(new(Id, 1), source.Token));
    }

    [Fact]
    public async Task UnexpectedRepositoryFailure_IsNotValidationOrConflict()
    {
        var failure = new ArgumentException("Unexpected persistence failure", "price");
        _repository.Create = _ => throw failure;

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => Commands.CreateAsync(new("Lens", null, 1, 1), Token));

        Assert.Same(failure, exception);
    }

    private static ProductForEdit Current() =>
        new(Product.Create(Stored.Name, Stored.Description, Stored.Price, Stored.Stock, Stored.CreatedAtUtc), Version);

    private static void Invalid<T>(string field, ProductResult<T> result)
    {
        Assert.Equal(ProductOutcome.ValidationFailure, result.Outcome);
        Assert.NotNull(result.Error);
        Assert.Equal(field, result.Error.Field);
        Assert.NotEmpty(result.Error.Message);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
