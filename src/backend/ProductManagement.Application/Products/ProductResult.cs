namespace ProductManagement.Application.Products;

public enum ProductOutcome
{
    Success,
    ValidationFailure,
    NotFound,
    InsufficientStock,
    StockOverflow,
    ConcurrencyConflict,
    IdentifierCapacityExhausted
}

public sealed record ValidationError(string Field, string Message);

public sealed class ProductResult<T>
{
    private ProductResult(ProductOutcome outcome, T? value, ValidationError? error)
    {
        Outcome = outcome;
        Value = value;
        Error = error;
    }

    public ProductOutcome Outcome { get; }
    public T? Value { get; }
    public ValidationError? Error { get; }

    public static ProductResult<T> Success(T value) => new(ProductOutcome.Success, value, null);

    public static ProductResult<T> Invalid(ValidationError error) =>
        new(ProductOutcome.ValidationFailure, default, error);

    public static ProductResult<T> Failure(ProductOutcome outcome) =>
        outcome is ProductOutcome.Success or ProductOutcome.ValidationFailure
            ? throw new ArgumentOutOfRangeException(nameof(outcome))
            : new(outcome, default, null);
}
