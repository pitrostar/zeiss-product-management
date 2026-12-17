using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProductManagement.Application.Products;

namespace ProductManagement.Api;

internal static class ApiErrors
{
    public static IActionResult InvalidModel(ActionContext context)
    {
        // Binding errors may include attempted values, CLR types or parser internals.
        var errors = context.ModelState.Where(pair => pair.Value?.Errors.Count > 0)
            .Select(pair => PublicField(pair.Key)).Distinct()
            .ToDictionary(field => field, _ => new[] { "A required value is missing or invalid." });
        return Validation(context.HttpContext, errors);
    }

    public static IActionResult Failure<T>(HttpContext context, ProductResult<T> result)
    {
        if (result.Error is { } error)
        {
            return Validation(context, new() { [PublicField(error.Field)] = [error.Message] });
        }

        var (status, code, title) = result.Outcome switch
        {
            ProductOutcome.NotFound => (404, "product_not_found", "Product not found."),
            ProductOutcome.InsufficientStock => (409, "insufficient_stock", "Insufficient stock."),
            ProductOutcome.StockOverflow => (409, "stock_overflow", "The stock limit would be exceeded."),
            ProductOutcome.ConcurrencyConflict => (409, "concurrency_conflict", "Reload the product before editing."),
            ProductOutcome.IdentifierCapacityExhausted => (500, "identifier_capacity_exhausted", "No product identifiers remain."),
            _ => throw new InvalidOperationException("Unexpected product outcome.")
        };

        return Result(context, new ProblemDetails { Status = status, Title = title }, code);
    }

    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    private static string PublicField(string key)
    {
        var field = key.TrimStart('$', '.').ToLowerInvariant();
        return field switch
        {
            "initialstock" => "stock",
            "expectedversion" => "version",
            "minimum" => "min",
            "maximum" => "max",
            "name" or "description" or "price" or "stock" or "version" or "id" or "quantity" or "min" or "max" => field,
            _ => "body"
        };
    }

    private static ObjectResult Validation(HttpContext context, Dictionary<string, string[]> errors) =>
        Result(context, new ValidationProblemDetails(errors) { Status = 400 }, "validation_failed");

    private static ObjectResult Result(HttpContext context, ProblemDetails problem, string code)
    {
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = TraceId(context);
        return new ObjectResult(problem) { StatusCode = problem.Status, ContentTypes = { "application/problem+json" } };
    }
}
