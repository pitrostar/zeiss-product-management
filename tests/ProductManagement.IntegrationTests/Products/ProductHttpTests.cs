using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductManagement.Application.Products;
using ProductManagement.Infrastructure.Persistence;
using ProductManagement.IntegrationTests.Persistence;

namespace ProductManagement.IntegrationTests.Products;

[Collection<SqlServerCollection>]
public sealed class ProductHttpTests(SqlServerFixture server) : IAsyncLifetime
{
    private const string Products = "/api/products";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly ApplicationDbContext _db = new(server.NewDatabase());
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", _db.Database.GetConnectionString()));
        await using var scope = _factory.Services.CreateAsyncScope();
        var configured = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection();
        var isolated = _db.Database.GetDbConnection();
        // Fail closed before making any HTTP requests if another configuration took precedence.
        Assert.Equal(isolated.DataSource, configured.DataSource);
        Assert.Equal(isolated.Database, configured.Database);
        await _db.Database.MigrateAsync(Token);
        _client = _factory.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _factory.DisposeAsync();
        await _db.DisposeAsync();
    }

    [Fact(Timeout = 60000)]
    public async Task CrudAsync_ReturnsLocationAndRejectsStaleEditsEvenWhenEquivalent()
    {
        var created = await CreateAsync(" Lens ", 0);
        Assert.Equal("Lens", created.Name);
        Assert.Equal(0, created.Price);
        Assert.Equal(0, created.Stock);
        Assert.Null(created.UpdatedAtUtc);
        Assert.Equal(TimeSpan.Zero, created.CreatedAtUtc.Offset);
        var path = $"{Products}/{created.Id}";
        var edit = new { name = " Frame ", description = " text ", price = 2.15m, created.Version };

        await NoContentAsync(await _client.PutAsJsonAsync(path, edit, Token));
        var updated = await GetAsync(created.Id);
        Assert.NotEqual(created.Version, updated.Version);
        Assert.NotNull(updated.UpdatedAtUtc);
        Assert.Equal(created with
        {
            Name = "Frame",
            Description = "text",
            Price = 2.15m,
            UpdatedAtUtc = updated.UpdatedAtUtc,
            Version = updated.Version
        }, updated);

        await ProblemAsync(await _client.PutAsJsonAsync(path, edit, Token), 409, "concurrency_conflict");
        await ProblemAsync(await _client.PutAsJsonAsync(path, edit with { price = 9m }, Token), 409, "concurrency_conflict");
        await NoContentAsync(await _client.PutAsJsonAsync(path, edit with { Version = updated.Version }, Token));
        Assert.Equal(updated, await GetAsync(created.Id));

        await NoContentAsync(await _client.DeleteAsync(path, Token));
        await ProblemAsync(await _client.GetAsync(path, Token), 404, "product_not_found");
        await ProblemAsync(await _client.DeleteAsync(path, Token), 404, "product_not_found");
        await ProblemAsync(await _client.PutAsJsonAsync(path, edit, Token), 404, "product_not_found");
        Assert.False(await _db.Products.AnyAsync(p => p.Id == created.Id, Token));
    }

    [Fact(Timeout = 60000)]
    public async Task InventoryAsync_ReturnsCommittedSnapshotsAndProtectsRejectedWrites()
    {
        var created = await CreateAsync("Lens", 4);
        var path = $"{Products}/{created.Id}";
        var added = await ReadAsync<ProductDto>(await _client.PostAsync($"{path}/add-to-stock/3", null, Token));
        Assert.Equal(7, added.Stock);
        Assert.NotEqual(created.Version, added.Version);
        Assert.NotNull(added.UpdatedAtUtc);
        Assert.Equal(added, await GetAsync(created.Id));

        var stale = new { name = "Edit", price = 2, created.Version };
        await ProblemAsync(await _client.PutAsJsonAsync(path, stale, Token), 409, "concurrency_conflict");
        await ProblemAsync(await _client.PostAsync($"{path}/add-to-stock/{int.MaxValue}", null, Token), 409, "stock_overflow");
        Assert.Equal(added, await GetAsync(created.Id));

        var zero = await ReadAsync<ProductDto>(await _client.PostAsync($"{path}/decrement-stock/7", null, Token));
        Assert.Equal(0, zero.Stock);
        Assert.NotEqual(added.Version, zero.Version);
        await ProblemAsync(await _client.PostAsync($"{path}/decrement-stock/1", null, Token), 409, "insufficient_stock");
        foreach (var operation in new[] { "add-to-stock", "decrement-stock" })
        {
            foreach (var invalid in new[] { "0", "-1", "abc", "2147483648" })
            {
                await InvalidAsync(await _client.PostAsync($"{path}/{operation}/{invalid}", null, Token), "quantity");
            }
            await ProblemAsync(await _client.PostAsync($"{Products}/999999/{operation}/1", null, Token), 404, "product_not_found");
        }
        Assert.Equal(zero, await GetAsync(created.Id));
    }

    [Fact(Timeout = 60000)]
    public async Task QueriesAsync_ReturnOrderedSeedsLiteralSubstringsAndInclusiveRanges()
    {
        var seeds = await ListAsync("");
        Assert.Equal(Enumerable.Range(100000, 8), seeds.Select(p => p.Id));
        Assert.Equal(new[] { 25, 8, 15, 12, 100, 5, 0, 150 }, seeds.Select(p => p.Stock));
        Assert.All(seeds, p => Assert.Equal(8, Convert.FromBase64String(p.Version).Length));
        var literal = await CreateAsync("LENS%_[a]", 5);

        Assert.Equal(new[] { seeds[0], seeds[2], seeds[4], seeds[6], literal }, await ListAsync("/search?name=%20eNs%20"));
        foreach (var term in new[] { "%", "_", "[a]" })
        {
            Assert.Equal(new[] { literal }, await ListAsync("/search?name=" + Uri.EscapeDataString(term)));
        }
        Assert.Empty(await ListAsync("/search?name=absent"));
        Assert.Empty(await ListAsync("/search?name="));
        Assert.Equal(new[] { seeds[5], seeds[6], literal }, await ListAsync("/stock-level?min=0&max=5"));
        Assert.Equal(new[] { seeds[6] }, await ListAsync("/stock-level?min=0&max=0"));
        Assert.Empty(await ListAsync("/stock-level?min=200&max=200"));
    }

    [Fact(Timeout = 60000)]
    public async Task BindingAsync_InvalidRoutesAndFiltersUsePublicFieldNames()
    {
        foreach (var id in new[] { "abc", "99999", "1000000", "2147483648" })
        {
            await InvalidAsync(await _client.GetAsync($"{Products}/{id}", Token), "id");
        }
        await InvalidAsync(await _client.GetAsync($"{Products}/search", Token), "name");
        await InvalidAsync(await _client.GetAsync($"{Products}/search?name={new string('x', 151)}", Token), "name");
        foreach (var (query, field) in new[]
        {
            ("min=0", "max"), ("max=0", "min"), ("min=-1&max=1", "min"),
            ("min=2&max=1", "max"), ("min=0&max=-1", "max"), ("min=text&max=1", "min")
        })
        {
            await InvalidAsync(await _client.GetAsync($"{Products}/stock-level?{query}", Token), field);
        }
    }

    [Fact(Timeout = 60000)]
    public async Task PricesAsync_ExactRepresentationsRoundTripThroughCreateAndUpdate()
    {
        foreach (var (number, expected) in new[]
        {
            ("0", 0m), ("1.2300", 1.23m), ("123e-2", 1.23m),
            ("9999999999999999.99", 9_999_999_999_999_999.99m)
        })
        {
            using var create = new StringContent(
                $$"""{"name":"Lens","price":{{number}},"stock":0}""", Encoding.UTF8, "application/json");
            var created = await ReadAsync<ProductDto>(await _client.PostAsync(Products, create, Token), HttpStatusCode.Created);
            Assert.Equal(expected, created.Price);
            Assert.Equal(expected, (await GetAsync(created.Id)).Price);

            var other = await CreateAsync("Frame", 1);
            using var update = new StringContent(
                $$"""{"name":"Updated","price":{{number}},"version":"{{other.Version}}"}""",
                Encoding.UTF8, "application/json");
            await NoContentAsync(await _client.PutAsync($"{Products}/{other.Id}", update, Token));
            Assert.Equal(expected, (await GetAsync(other.Id)).Price);
        }
    }

    [Fact(Timeout = 60000)]
    public async Task CreateAsync_InvalidBodiesReturnSafeErrorsWithoutInserting()
    {
        var before = await ListAsync("");
        foreach (var (json, field) in new[]
        {
            ("""{"price":0,"stock":0}""", "name"),
            ("""{"name":"Lens","stock":0}""", "price"),
            ("""{"name":"Lens","price":0}""", "stock"),
            ("""{"name":"Lens","price":1e-40,"stock":0}""", "price"),
            ("""{"name":"Lens","price":1.001,"stock":0}""", "price"),
            ("""{"name":"Lens","price":"1","stock":0}""", "price"),
            ("""{"name":"Lens","price":0,"stock":-1}""", "stock"),
            ("""{"name":"Lens","price":0,"stock":1.1}""", "stock"),
            ("""{"name":"Lens","price":0,"stock":null}""", "stock"),
            ("""{"name":"Lens","price":0,"stock":0,"id":123456}""", "id"),
            ("""{"name":"Lens","price":0,"stock":0,"version":"fake"}""", "version"),
            ("""{"name":"Lens","price":0,"stock":0,"createdAtUtc":null}""", "body"),
            ("{", "body")
        })
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            await InvalidAsync(await _client.PostAsync(Products, content, Token), field);
        }
        Assert.Equal(before, await ListAsync(""));
    }

    [Fact(Timeout = 60000)]
    public async Task UpdateAsync_RejectsMissingFieldsAndReadOnlyPropertiesWithoutWriting()
    {
        var product = await CreateAsync("Lens", 7);
        var path = $"{Products}/{product.Id}";
        var valid = new { name = "New", product.Version, price = 0 };
        await InvalidAsync(await _client.PutAsJsonAsync(path, new { valid.name, valid.price }, Token), "version");
        await InvalidAsync(await _client.PutAsJsonAsync(path, valid with { Version = "bad" }, Token), "version");
        await InvalidAsync(await _client.PutAsJsonAsync(path, new { valid.name, valid.Version }, Token), "price");
        await InvalidAsync(await _client.PutAsJsonAsync(path, new { valid.Version, valid.price }, Token), "name");
        await InvalidAsync(await _client.PutAsJsonAsync(path, new { valid.name, valid.Version, valid.price, stock = 2 }, Token), "stock");
        await InvalidAsync(await _client.PutAsJsonAsync(path, new { valid.name, valid.Version, valid.price, id = 100000 }, Token), "id");
        using var rounded = new StringContent(
            $$"""{"name":"New","price":1.00000000000000000000000000001,"version":"{{product.Version}}"}""",
            Encoding.UTF8, "application/json");
        await InvalidAsync(await _client.PutAsync(path, rounded, Token), "price");
        Assert.Equal(product, await GetAsync(product.Id));
        await NoContentAsync(await _client.PutAsJsonAsync(path, valid, Token));
        Assert.Equal(7, (await GetAsync(product.Id)).Stock);
    }

    [Fact(Timeout = 60000)]
    public async Task CreateAsync_ExhaustedIsolatedSequenceReturnsControlledFailure()
    {
        await _db.Database.ExecuteSqlRawAsync("ALTER SEQUENCE dbo.ProductIdSequence RESTART WITH 999999", Token);
        Assert.Equal(999999, (await CreateAsync("Last", 0)).Id);
        var before = await ListAsync("");

        var response = await _client.PostAsJsonAsync(Products, new { name = "Next", price = 0, stock = 0 }, Token);

        await ProblemAsync(response, 500, "identifier_capacity_exhausted");
        Assert.Equal(before, await ListAsync(""));
    }

    private async Task<ProductDto> CreateAsync(string name, int stock)
    {
        using var response = await _client.PostAsJsonAsync(Products, new { name, price = 0, stock }, Token);
        var body = await ReadAsync<JsonElement>(response, HttpStatusCode.Created);
        var product = body.Deserialize<ProductDto>(JsonSerializerOptions.Web)!;
        Assert.Equal(new[] { "createdAtUtc", "description", "id", "name", "price", "stock", "updatedAtUtc", "version" },
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.InRange(product.Id, 100000, 999999);
        Assert.Equal(8, Convert.FromBase64String(product.Version).Length);
        Assert.Equal(new Uri(_client.BaseAddress!, $"{Products}/{product.Id}"), response.Headers.Location);
        Assert.Equal(product, await ReadAsync<ProductDto>(await _client.GetAsync(response.Headers.Location, Token)));
        return product;
    }

    private async Task<ProductDto[]> ListAsync(string suffix) =>
        await ReadAsync<ProductDto[]>(await _client.GetAsync(Products + suffix, Token));

    private async Task<ProductDto> GetAsync(int id) =>
        await ReadAsync<ProductDto>(await _client.GetAsync($"{Products}/{id}", Token));

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<T>(Token))!;
    }

    private static async Task NoContentAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
    }

    private static async Task InvalidAsync(HttpResponseMessage response, string field)
    {
        var problem = await ProblemAsync(response, 400, "validation_failed");
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(field).EnumerateArray());
    }

    internal static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadAsStringAsync(Token);
        Assert.DoesNotContain("ProductIdSequence", json);
        Assert.DoesNotContain("error 11728", json);
        Assert.DoesNotContain("Exception", json);
        Assert.DoesNotContain("Server=", json);
        Assert.DoesNotContain("SELECT ", json);
        var problem = JsonSerializer.Deserialize<JsonElement>(json);
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("title").GetString()));
        return problem;
    }
}
