using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using ProductManagement.Application.Products;

namespace ProductManagement.Api.Products;

[ApiController]
[Route("api/products")]
[ProducesResponseType<ProblemDetails>(500, "application/problem+json")]
public sealed class ProductsController(ProductCommands commands, ProductQueries queries) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List all products in ID order, including zero stock.")]
    [ProducesResponseType<ProductDto[]>(200, "application/json")]
    public async Task<IActionResult> ListAsync(CancellationToken cancellationToken) =>
        Ok(await queries.GetAllAsync(cancellationToken));

    [HttpGet("{id}", Name = nameof(GetAsync))]
    [EndpointSummary("Get a product and its current version.")]
    [ProducesResponseType<ProductDto>(200, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    public async Task<IActionResult> GetAsync(int id, CancellationToken cancellationToken) =>
        Respond(await queries.GetAsync(id, cancellationToken));

    [HttpPost]
    [EndpointSummary("Create a product with a generated ID and return its location.")]
    [ProducesResponseType<ProductDto>(201, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(415, "application/problem+json")]
    public async Task<IActionResult> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var result = await commands.CreateAsync(
            new(request.Name, request.Description, request.Price!.Value, request.Stock!.Value), cancellationToken);

        return result.Outcome == ProductOutcome.Success
            ? CreatedAtRoute(nameof(GetAsync), new { id = result.Value!.Id }, result.Value)
            : ApiErrors.Failure(HttpContext, result);
    }

    [HttpPut("{id}")]
    [EndpointSummary("Replace details with the current version. Stale edits conflict, including no-ops.")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(409, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(415, "application/problem+json")]
    public async Task<IActionResult> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var result = await commands.UpdateAsync(
            new(id, request.Name, request.Description, request.Price!.Value, request.Version), cancellationToken);

        return result.Outcome == ProductOutcome.Success ? NoContent() : ApiErrors.Failure(HttpContext, result);
    }

    [HttpDelete("{id}")]
    [EndpointSummary("Hard-delete the current product without checking its version.")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var result = await commands.DeleteAsync(id, cancellationToken);
        return result.Outcome == ProductOutcome.Success ? NoContent() : ApiErrors.Failure(HttpContext, result);
    }

    [HttpPost("{id}/add-to-stock/{quantity}")]
    [EndpointSummary("Add stock atomically and return the updated product.")]
    [ProducesResponseType<ProductDto>(200, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(409, "application/problem+json")]
    public async Task<IActionResult> AddStockAsync(int id, int quantity, CancellationToken cancellationToken) =>
        Respond(await commands.AddStockAsync(new(id, quantity), cancellationToken));

    [HttpPost("{id}/decrement-stock/{quantity}")]
    [EndpointSummary("Decrement stock atomically and return the updated product.")]
    [ProducesResponseType<ProductDto>(200, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(404, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(409, "application/problem+json")]
    public async Task<IActionResult> DecrementStockAsync(int id, int quantity, CancellationToken cancellationToken) =>
        Respond(await commands.DecrementStockAsync(new(id, quantity), cancellationToken));

    [HttpGet("search")]
    [EndpointSummary("Find literal, case-insensitive name substrings. Trimmed blanks return an empty array.")]
    [ProducesResponseType<ProductDto[]>(200, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    public async Task<IActionResult> SearchAsync([FromQuery, BindRequired] string? name, CancellationToken cancellationToken) =>
        Respond(await queries.SearchAsync(name ?? string.Empty, cancellationToken));

    [HttpGet("stock-level")]
    [EndpointSummary("Filter by inclusive stock bounds with min ≤ max, in ID order.")]
    [ProducesResponseType<ProductDto[]>(200, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(400, "application/problem+json")]
    public async Task<IActionResult> FilterAsync([FromQuery, BindRequired] int min, [FromQuery, BindRequired] int max,
        CancellationToken cancellationToken) =>
        Respond(await queries.FilterAsync(new(min, max), cancellationToken));

    private IActionResult Respond<T>(ProductResult<T> result) =>
        result.Outcome == ProductOutcome.Success ? Ok(result.Value) : ApiErrors.Failure(HttpContext, result);
}
