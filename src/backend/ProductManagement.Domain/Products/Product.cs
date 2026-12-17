namespace ProductManagement.Domain.Products;

public sealed class Product
{
    private const decimal MaximumPrice = 9_999_999_999_999_999.99m;

    private Product()
    {
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public int Stock { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    public static Product Create(string name, string? description, decimal price, int stock, DateTimeOffset utcNow)
    {
        ValidateUtc(utcNow);
        ArgumentOutOfRangeException.ThrowIfNegative(stock);
        (name, description) = ValidateDetails(name, description, price);

        return new Product
        {
            Name = name,
            Description = description,
            Price = price,
            Stock = stock,
            CreatedAtUtc = utcNow
        };
    }

    public void UpdateDetails(string name, string? description, decimal price, DateTimeOffset utcNow)
    {
        ValidateUtc(utcNow);
        (name, description) = ValidateDetails(name, description, price);

        if (Name == name && Description == description && Price == price)
        {
            return;
        }

        Name = name;
        Description = description;
        Price = price;
        UpdatedAtUtc = utcNow;
    }

    public StockAdjustmentResult AddStock(int quantity, DateTimeOffset utcNow)
    {
        ValidateUtc(utcNow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (quantity > int.MaxValue - Stock)
        {
            return StockAdjustmentResult.Overflow;
        }

        Stock += quantity;
        UpdatedAtUtc = utcNow;
        return StockAdjustmentResult.Applied;
    }

    public StockAdjustmentResult DecrementStock(int quantity, DateTimeOffset utcNow)
    {
        ValidateUtc(utcNow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (quantity > Stock)
        {
            return StockAdjustmentResult.InsufficientStock;
        }

        Stock -= quantity;
        UpdatedAtUtc = utcNow;
        return StockAdjustmentResult.Applied;
    }

    private static (string Name, string? Description) ValidateDetails(string name, string? description, decimal price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        if (name.Length > 150)
        {
            throw new ArgumentOutOfRangeException(nameof(name), "Name cannot exceed 150 characters.");
        }

        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description?.Length > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(description), "Description cannot exceed 1000 characters.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(price, MaximumPrice);
        if (decimal.Round(price, 2) != price)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be representable in whole cents.");
        }

        return (name, description);
    }

    private static void ValidateUtc(DateTimeOffset utcNow)
    {
        if (utcNow.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be UTC.", nameof(utcNow));
        }
    }
}
