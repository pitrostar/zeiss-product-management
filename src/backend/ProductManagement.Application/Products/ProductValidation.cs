using ProductManagement.Domain.Products;

namespace ProductManagement.Application.Products;

internal static class ProductValidation
{
    public static ValidationError? Id(int id) =>
        id is < 100000 or > 999999 ? new("Id", "Provide a six-digit product ID.") : null;

    public static ValidationError? Details(string name, string? description, decimal price)
    {
        try
        {
            Product.ValidateDetails(name, description, price);
            return null;
        }
        catch (ArgumentException exception) when (exception.ParamName is "name" or "description" or "price")
        {
            return exception.ParamName switch
            {
                "name" => new("Name", "Provide a name of 1–150 characters after trimming."),
                "description" => new("Description", "Use at most 1,000 characters after trimming."),
                _ => new("Price", "Provide a non-negative price in whole cents up to 9999999999999999.99.")
            };
        }
    }

    public static ValidationError? Version(string version)
    {
        Span<byte> bytes = stackalloc byte[8];
        if (version is not { Length: 12 } || !Convert.TryFromBase64String(version, bytes, out var length)
            || length != bytes.Length || Convert.ToBase64String(bytes) != version)
        {
            return new("ExpectedVersion", "Provide the unmodified product version.");
        }

        return null;
    }
}
