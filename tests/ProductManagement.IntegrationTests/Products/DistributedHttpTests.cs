using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Application.Products;
using ProductManagement.Infrastructure.Persistence;
using ProductManagement.IntegrationTests.Persistence;

namespace ProductManagement.IntegrationTests.Products;

[Collection<SqlServerCollection>]
public sealed class DistributedHttpTests(SqlServerFixture server, ITestOutputHelper output)
{
    private const string Products = "/api/products";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(Timeout = 120000)]
    public Task CreateAsync_TwoProcessesReturnUniqueIdsMatchingAllNewRows() =>
        WithHostsAsync(async (db, first, second) =>
        {
            var before = await db.Products.Select(p => new { p.Id, p.Name }).ToListAsync(Token);

            var created = await CompeteAsync(100, async i =>
            {
                var (writer, reader) = i % 2 == 0 ? (first, second) : (second, first);
                var product = await CreateAsync(writer, $"Distributed lens {i}", 1);
                Assert.Equal(product, await reader.GetFromJsonAsync<ProductDto>($"{Products}/{product.Id}", Token));
                return product;
            });

            Assert.Equal(100, created.Select(p => p.Id).Distinct().Count());
            var persisted = await db.Products.OrderBy(p => p.Id).Select(p => new { p.Id, p.Name }).ToListAsync(Token);
            Assert.Equal(before.Concat(created.Select(p => new { p.Id, p.Name })).OrderBy(p => p.Id), persisted);
        });

    [Theory(Timeout = 120000)]
    [InlineData("decrement-stock", 10, 20, 10, 0, "insufficient_stock")]
    [InlineData("add-to-stock", 10, 100, 100, 110, null)]
    [InlineData("add-to-stock", int.MaxValue - 3, 12, 3, int.MaxValue, "stock_overflow")]
    public Task AdjustStockAsync_TwoProcessesReturnEveryCommittedBalance(
        string operation, int initial, int requests, int successes, int final, string? rejection) =>
        WithHostsAsync(async (db, first, second) =>
        {
            var product = await CreateAsync(first, "Lens", initial);
            var path = $"{Products}/{product.Id}/{operation}/1";

            var results = await CompeteAsync(requests, async i =>
            {
                var client = i % 2 == 0 ? first : second;
                using var response = await client.PostAsync(path, null, Token);
                if (response.StatusCode == HttpStatusCode.Conflict)
                {
                    Assert.NotNull(rejection);
                    await ProductHttpTests.ProblemAsync(response, 409, rejection);
                    return null;
                }
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var updated = await response.Content.ReadFromJsonAsync<ProductDto>(Token);
                Assert.NotNull(updated);
                Assert.Equal(product.Id, updated.Id);
                Assert.NotEqual(product.Version, updated.Version);
                Assert.Equal(8, Convert.FromBase64String(updated.Version).Length);
                return updated;
            });

            var accepted = results.OfType<ProductDto>().ToArray();
            Assert.Equal(successes, accepted.Length);
            Assert.Equal(requests - successes, results.Count(p => p is null));
            Assert.Equal(successes, accepted.Select(p => p.Version).Distinct().Count());
            var lowest = final < initial ? final : initial + 1;
            Assert.Equal(Enumerable.Range(lowest, successes), accepted.Select(p => p.Stock).Order());
            Assert.Equal(final, (await db.Products.AsNoTracking().SingleAsync(p => p.Id == product.Id, Token)).Stock);
        });

    [Fact(Timeout = 120000)]
    public Task UpdateAsync_StockChangeOnOtherProcessInvalidatesOriginalVersion() =>
        WithHostsAsync(async (db, first, second) =>
        {
            var created = await CreateAsync(first, "Lens", 10);
            var path = $"{Products}/{created.Id}";
            var original = await first.GetFromJsonAsync<ProductDto>(path, Token);
            Assert.NotNull(original);
            Assert.Equal(created, original);
            var edit = new { name = "Frame", description = "Updated", price = 3m, original.Version };

            using var adjustment = await second.PostAsync($"{path}/add-to-stock/1", null, Token);
            Assert.Equal(HttpStatusCode.OK, adjustment.StatusCode);
            var adjusted = await adjustment.Content.ReadFromJsonAsync<ProductDto>(Token);
            Assert.NotNull(adjusted);
            Assert.NotEqual(original.Version, adjusted.Version);
            Assert.Equal(original with { Stock = 11, Version = adjusted.Version, UpdatedAtUtc = adjusted.UpdatedAtUtc }, adjusted);

            using var stale = await first.PutAsJsonAsync(path, edit, Token);
            await ProductHttpTests.ProblemAsync(stale, 409, "concurrency_conflict");
            Assert.Equal(adjusted, await first.GetFromJsonAsync<ProductDto>(path, Token));

            using var refreshed = await first.PutAsJsonAsync(path, edit with { Version = adjusted.Version }, Token);
            Assert.Equal(HttpStatusCode.NoContent, refreshed.StatusCode);
            var saved = await db.Products.AsNoTracking().SingleAsync(p => p.Id == created.Id, Token);
            Assert.Equal((edit.name, edit.description, edit.price, 11), (saved.Name, saved.Description, saved.Price, saved.Stock));
        });

    [Fact(Timeout = 60000)]
    public async Task StartAsync_UnmarkedDatabaseRefusesWrites()
    {
        await using var db = new ApplicationDbContext(server.NewDatabase());
        var connection = db.Database.GetDbConnection();
        var connectionString = connection.ConnectionString;
        await db.Database.MigrateAsync(Token);
        Process child;
        await using (var host = new ApiProcess())
        {
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                host.StartAsync(connectionString, connection.Database, Token));

            Assert.Contains("database marker", failure.Message);
            child = Process.GetProcessById(host.Id);
        }

        using (child)
        {
            Assert.True(child.HasExited, "The rejected API process survived disposal.");
            output.WriteLine($"PID {child.Id} refused the unmarked database and exited.");
        }
    }

    private async Task WithHostsAsync(Func<ApplicationDbContext, HttpClient, HttpClient, Task> scenario)
    {
        await using var db = new ApplicationDbContext(server.NewDatabase());
        var connection = db.Database.GetDbConnection();
        var marker = connection.Database;
        Assert.StartsWith("Products_", marker);
        var connectionString = connection.ConnectionString;
        await db.Database.MigrateAsync(Token);
        Assert.Equal(1, await db.Products.Where(p => p.Id == 100000)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Name, marker), Token));

        await using var a = new ApiProcess();
        await using var b = new ApiProcess();
        var first = await a.StartAsync(connectionString, marker, Token);
        var second = await b.StartAsync(connectionString, marker, Token);
        Assert.NotEqual(a.Id, b.Id);
        Assert.NotEqual(first.BaseAddress, second.BaseAddress);
        output.WriteLine($"Database {marker}: PID {a.Id} at {first.BaseAddress}, PID {b.Id} at {second.BaseAddress}");

        await scenario(db, first, second);
    }

    private static async Task<ProductDto> CreateAsync(HttpClient client, string name, int stock)
    {
        using var response = await client.PostAsJsonAsync(Products, new { name, price = 1m, stock }, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<ProductDto>(Token);
        Assert.NotNull(product);
        Assert.Equal(name, product.Name);
        Assert.Equal(stock, product.Stock);
        Assert.InRange(product.Id, 100000, 999999);
        Assert.Equal(new Uri(client.BaseAddress!, $"{Products}/{product.Id}"), response.Headers.Location);
        return product;
    }

    private static async Task<T[]> CompeteAsync<T>(int requests, Func<int, Task<T>> send)
    {
        var results = new List<T>(requests);
        foreach (var batch in Enumerable.Range(0, requests).Chunk(20))
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var pending = batch.Select(async i =>
            {
                await gate.Task;
                return await send(i);
            }).ToArray();
            gate.SetResult();
            results.AddRange(await Task.WhenAll(pending));
        }
        return results.ToArray();
    }
}
