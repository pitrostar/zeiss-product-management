using ProductManagement.Domain.Products;

namespace ProductManagement.Domain.UnitTests.Products;

public sealed class ProductTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Changed = Created.AddMinutes(1);
    private static readonly DateTimeOffset Later = Created.AddMinutes(2);
    private static readonly DateTimeOffset NonUtc = Later.ToOffset(TimeSpan.FromHours(1));

    [Fact]
    public void Create_ValidDetails_ReturnsNormalizedTransientProduct()
    {
        var product = Product.Create("  Camera lens\t", "  Wide  angle  ", 19.95m, 4, Created);

        Assert.Equal(0, product.Id);
        Assert.Equal("Camera lens", product.Name);
        Assert.Equal("Wide  angle", product.Description);
        Assert.Equal(19.95m, product.Price);
        Assert.Equal(4, product.Stock);
        Assert.Equal(Created, product.CreatedAtUtc);
        Assert.Null(product.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(150)]
    public void Create_ValidLengthAfterTrimming_AcceptsNameAndMaximumDescription(int nameLength)
    {
        var name = new string('n', nameLength);
        var description = new string('d', 1000);

        var product = Product.Create($" {name} ", $" {description} ", 0m, 0, Created);

        Assert.Equal(name, product.Name);
        Assert.Equal(description, product.Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n")]
    public void Create_MissingName_RejectsInput(string? name)
    {
        var error = Assert.ThrowsAny<ArgumentException>(() => Product.Create(name!, null, 0m, 0, Created));

        Assert.Equal("name", error.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n")]
    public void Create_AbsentDescription_StoresNull(string? description)
    {
        var product = Product.Create("Lens", description, 0m, 0, Created);

        Assert.Null(product.Description);
    }

    [Fact]
    public void Create_OverlongName_RejectsInput()
    {
        var name = new string('n', 151);

        Assert.Throws<ArgumentOutOfRangeException>("name", () => Product.Create(name, null, 1m, 0, Created));
    }

    [Fact]
    public void Create_OverlongDescription_RejectsInput()
    {
        var description = new string('d', 1001);

        Assert.Throws<ArgumentOutOfRangeException>("description",
            () => Product.Create("Lens", description, 1m, 0, Created));
    }

    public static TheoryData<decimal> ValidPrices => [0m, 1.230m, 9_999_999_999_999_999.99m];

    [Theory]
    [MemberData(nameof(ValidPrices))]
    public void Create_RepresentablePrice_PreservesValueAndZeroStock(decimal price)
    {
        var product = Product.Create("Lens", null, price, 0, Created);

        Assert.Equal(price, product.Price);
        Assert.Equal(0, product.Stock);
    }

    public static TheoryData<decimal> InvalidPrices => [-0.01m, 1.231m, 10_000_000_000_000_000m];

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Create_InvalidPrice_RejectsInput(decimal price)
    {
        Assert.Throws<ArgumentOutOfRangeException>("price", () => Product.Create("Lens", null, price, 1, Created));
    }

    [Fact]
    public void Create_NegativeStock_RejectsInput()
    {
        Assert.Throws<ArgumentOutOfRangeException>("stock", () => Product.Create("Lens", null, 1m, -1, Created));
    }

    [Fact]
    public void Create_NonUtcTimestamp_RejectsInput()
    {
        Assert.Throws<ArgumentException>("utcNow", () => Product.Create("Lens", null, 1m, 1, NonUtc));
    }

    [Fact]
    public void UpdateDetails_ChangedValues_NormalizesDetailsAndPreservesIdentityCreationAndStock()
    {
        var product = Product.Create("Lens", null, 1m, 5, Created);
        var id = product.Id;

        product.UpdateDetails("  Filter ", " Green ", 2.50m, Changed);

        Assert.Equal("Filter", product.Name);
        Assert.Equal("Green", product.Description);
        Assert.Equal(2.50m, product.Price);
        Assert.Equal(Changed, product.UpdatedAtUtc);
        Assert.Equal(id, product.Id);
        Assert.Equal(Created, product.CreatedAtUtc);
        Assert.Equal(5, product.Stock);
    }

    [Fact]
    public void UpdateDetails_OnlyDescriptionCleared_RecordsChange()
    {
        var product = Product.Create("Lens", "Wide", 1m, 5, Created);

        product.UpdateDetails("Lens", "  ", 1m, Changed);

        Assert.Null(product.Description);
        Assert.Equal(Changed, product.UpdatedAtUtc);
    }

    [Fact]
    public void UpdateDetails_EquivalentNormalizedValues_PreservesPreviousTimestamp()
    {
        var product = Product.Create("Lens", null, 1m, 5, Created);
        product.UpdateDetails("Lens", null, 2m, Changed);
        Assert.Equal(Changed, product.UpdatedAtUtc);
        var before = Snapshot(product);

        product.UpdateDetails(" Lens ", "  ", 2.00m, Later);

        Assert.Equal(before, Snapshot(product));
    }

    [Fact]
    public void UpdateDetails_InvalidArguments_LeaveAllStateUnchanged()
    {
        var product = PreviouslyChangedProduct();
        var before = Snapshot(product);

        Assert.Throws<ArgumentException>("name", () => product.UpdateDetails(" ", "New", 2m, Later));
        Assert.Equal(before, Snapshot(product));

        Assert.Throws<ArgumentOutOfRangeException>("description",
            () => product.UpdateDetails("Filter", new string('d', 1001), 2m, Later));
        Assert.Equal(before, Snapshot(product));

        Assert.Throws<ArgumentException>("utcNow", () => product.UpdateDetails("Filter", "New", 2m, NonUtc));
        Assert.Equal(before, Snapshot(product));
    }

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void UpdateDetails_InvalidPrice_LeavesAllStateUnchanged(decimal price)
    {
        var product = PreviouslyChangedProduct();
        var before = Snapshot(product);

        Assert.Throws<ArgumentOutOfRangeException>("price", () => product.UpdateDetails("Filter", "New", price, Later));

        Assert.Equal(before, Snapshot(product));
    }

    [Theory]
    [InlineData(3, 2, 5)]
    [InlineData(0, 4, 4)]
    [InlineData(1, int.MaxValue - 1, int.MaxValue)]
    public void AddStock_ValidQuantity_UpdatesBalanceAndTimestamp(int initial, int quantity, int expected)
    {
        var product = Product.Create("Lens", null, 1m, initial, Created);

        var result = product.AddStock(quantity, Changed);

        Assert.Equal(StockAdjustmentResult.Applied, result);
        Assert.Equal(expected, product.Stock);
        Assert.Equal(Changed, product.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(5, 2, 3)]
    [InlineData(5, 5, 0)]
    public void DecrementStock_ValidQuantity_UpdatesBalanceAndTimestamp(int initial, int quantity, int expected)
    {
        var product = Product.Create("Lens", null, 1m, initial, Created);

        var result = product.DecrementStock(quantity, Changed);

        Assert.Equal(StockAdjustmentResult.Applied, result);
        Assert.Equal(expected, product.Stock);
        Assert.Equal(Changed, product.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void StockAdjustments_NonPositiveQuantity_LeaveAllStateUnchanged(int quantity)
    {
        var product = PreviouslyChangedProduct();
        var before = Snapshot(product);

        Assert.Throws<ArgumentOutOfRangeException>("quantity", () => product.AddStock(quantity, Later));
        Assert.Equal(before, Snapshot(product));

        Assert.Throws<ArgumentOutOfRangeException>("quantity", () => product.DecrementStock(quantity, Later));
        Assert.Equal(before, Snapshot(product));
    }

    [Fact]
    public void StockAdjustments_NonUtcTimestamp_LeaveAllStateUnchanged()
    {
        var product = PreviouslyChangedProduct();
        var before = Snapshot(product);

        Assert.Throws<ArgumentException>("utcNow", () => product.AddStock(1, NonUtc));
        Assert.Equal(before, Snapshot(product));

        Assert.Throws<ArgumentException>("utcNow", () => product.DecrementStock(1, NonUtc));
        Assert.Equal(before, Snapshot(product));
    }

    [Fact]
    public void AddStock_Overflow_ReturnsConflictWithoutChangingState()
    {
        var product = PreviouslyChangedProduct();
        var before = Snapshot(product);

        var result = product.AddStock(int.MaxValue, Later);

        Assert.Equal(StockAdjustmentResult.Overflow, result);
        Assert.Equal(before, Snapshot(product));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void DecrementStock_InsufficientStock_ReturnsConflictWithoutChangingState(int initial)
    {
        var product = Product.Create("Lens", null, 1m, initial, Created);
        product.UpdateDetails("Filter", "Green", 2m, Changed);
        var before = Snapshot(product);

        var result = product.DecrementStock(3, Later);

        Assert.Equal(StockAdjustmentResult.InsufficientStock, result);
        Assert.Equal(before, Snapshot(product));
    }

    private static Product PreviouslyChangedProduct()
    {
        var product = Product.Create("Lens", "Wide", 1m, 2, Created);
        product.AddStock(1, Changed);
        return product;
    }

    private static (int, string, string?, decimal, int, DateTimeOffset, DateTimeOffset?) Snapshot(Product product) =>
        (product.Id, product.Name, product.Description, product.Price, product.Stock,
            product.CreatedAtUtc, product.UpdatedAtUtc);
}
