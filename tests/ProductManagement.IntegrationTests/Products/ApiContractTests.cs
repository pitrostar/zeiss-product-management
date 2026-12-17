using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ProductManagement.Application.Products;

namespace ProductManagement.IntegrationTests.Products;

public sealed class ApiContractTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OpenApiAsync_DescribesAllOperationsAndMatchesJsonContracts()
    {
        await using var factory = Host("Development");
        using var client = factory.CreateClient();
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);
        var paths = document.GetProperty("paths");
        var expected = new[]
        {
            ("", "get", "200"), ("", "post", "201"), ("/{id}", "get", "200"),
            ("/{id}", "put", "204"), ("/{id}", "delete", "204"),
            ("/{id}/add-to-stock/{quantity}", "post", "200"),
            ("/{id}/decrement-stock/{quantity}", "post", "200"),
            ("/search", "get", "200"), ("/stock-level", "get", "200")
        };
        foreach (var (suffix, method, success) in expected)
        {
            var operation = paths.GetProperty("/api/products" + suffix).GetProperty(method);
            var responses = operation.GetProperty("responses");
            Assert.True(responses.TryGetProperty(success, out _));
            var serverError = success == "201" ? "identifier_capacity_exhausted or internal_error" : "internal_error";
            Assert.Equal(serverError, responses.GetProperty("500").GetProperty("description").GetString());
            var conflict = (suffix, method) switch
            {
                ("/{id}", "put") => "concurrency_conflict",
                ("/{id}/add-to-stock/{quantity}", "post") => "stock_overflow",
                ("/{id}/decrement-stock/{quantity}", "post") => "insufficient_stock",
                _ => null
            };
            Assert.Equal(conflict is not null, responses.TryGetProperty("409", out var response));
            if (conflict is not null)
            {
                Assert.Equal(conflict, response.GetProperty("description").GetString());
            }
            if (suffix.StartsWith("/{id}", StringComparison.Ordinal))
            {
                Assert.Equal("product_not_found", responses.GetProperty("404").GetProperty("description").GetString());
            }
            if (suffix != "" || method != "get")
            {
                Assert.StartsWith("validation_failed", responses.GetProperty("400").GetProperty("description").GetString());
                var error = responses.GetProperty("400").GetProperty("content").GetProperty("application/problem+json");
                Assert.EndsWith("/ValidationProblemDetails", error.GetProperty("schema").GetProperty("$ref").GetString());
            }
            if (operation.TryGetProperty("parameters", out var parameters))
            {
                foreach (var parameter in parameters.EnumerateArray())
                {
                    Assert.True(parameter.GetProperty("required").GetBoolean());
                    if (parameter.GetProperty("name").GetString() == "id")
                    {
                        var id = parameter.GetProperty("schema");
                        Assert.Equal(100000, id.GetProperty("minimum").GetInt32());
                        Assert.Equal(999999, id.GetProperty("maximum").GetInt32());
                    }
                }
            }
        }

        var schemas = document.GetProperty("components").GetProperty("schemas");
        foreach (var (model, field) in new[] { ("CreateProductRequest", "stock"), ("UpdateProductRequest", "version") })
        {
            var request = schemas.GetProperty(model);
            Assert.False(request.GetProperty("additionalProperties").GetBoolean());
            Assert.Equal(new[] { "name", "price", field }, request.GetProperty("required").Deserialize<string[]>());
            var fields = request.GetProperty("properties");
            Assert.Equal("number", fields.GetProperty("price").GetProperty("type").GetString());
            Assert.Equal(field == "stock" ? "integer" : "string", fields.GetProperty(field).GetProperty("type").GetString());
        }
        var dto = schemas.GetProperty("ProductDto").GetProperty("properties");
        Assert.Equal(new[] { "id", "name", "description", "price", "stock", "createdAtUtc", "updatedAtUtc", "version" },
            dto.EnumerateObject().Select(field => field.Name));
        Assert.Contains("Base64", dto.GetProperty("version").GetProperty("description").GetString());
        Assert.Contains("Swagger UI", await client.GetStringAsync("/swagger/index.html", Token));
        Assert.Contains("/openapi/v1.json", await client.GetStringAsync("/swagger/index.js", Token));
    }

    [Fact]
    public async Task ProductionAsync_HidesDocumentationAndUnexpectedFailureDetails()
    {
        await using var factory = Host("Production", new ArgumentException("SELECT private FROM internal; Server=private"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products", Token);

        var problem = await ProductHttpTests.ProblemAsync(response, 500, "internal_error");
        Assert.DoesNotContain("private", problem.GetRawText());
        Assert.False(problem.TryGetProperty("exception", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html", Token)).StatusCode);
    }

    [Fact]
    public async Task CancellationAsync_ActiveRequestReturnsSafeServerError()
    {
        await using var factory = Host("Production", new OperationCanceledException("private timeout"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products", Token);

        var problem = await ProductHttpTests.ProblemAsync(response, 500, "internal_error");
        Assert.DoesNotContain("private", problem.GetRawText());
    }

    [Fact(Timeout = 15000)]
    public async Task CancellationAsync_ClientDisconnectCancelsInFlightRequest()
    {
        var filter = new WaitForDisconnect();
        await using var factory = Host("Production").WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.Configure<MvcOptions>(options => options.Filters.Add(filter))));
        using var client = factory.CreateClient();
        using var disconnect = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var request = client.GetAsync("/api/products", disconnect.Token);
        var aborted = await filter.Started.Task.WaitAsync(Token);
        disconnect.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        Assert.True(aborted.IsCancellationRequested);
    }

    private sealed class WaitForDisconnect : IAsyncResourceFilter
    {
        public TaskCompletionSource<CancellationToken> Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
        {
            var aborted = context.HttpContext.RequestAborted;
            Started.SetResult(aborted);
            await Task.Delay(Timeout.Infinite, aborted);
        }
    }

    private static WebApplicationFactory<Program> Host(string environment, Exception? failure = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=127.0.0.1,1;Database=Unused");
            if (failure is not null)
            {
                builder.ConfigureTestServices(services =>
                    services.AddScoped<IProductRepository>(_ => throw failure));
            }
        });
}
