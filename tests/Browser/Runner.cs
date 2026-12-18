using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Infrastructure.Persistence;
using ProductManagement.IntegrationTests.Persistence;
using ProductManagement.IntegrationTests.Products;

internal static class Runner
{
    public static async Task<int> Main(string[] args)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            timeout.Cancel();
        };
        var token = timeout.Token;
        await using var server = new SqlServerFixture();
        await server.InitializeAsync();
        await using var db = new ApplicationDbContext(server.NewDatabase());
        var connection = db.Database.GetDbConnection();
        var marker = connection.Database;
        var endpoint = connection.DataSource.Split(',');
        if (endpoint.Length != 2 || endpoint[0] is not ("127.0.0.1" or "localhost") ||
            !ushort.TryParse(endpoint[1], out var port) || port == 0 ||
            !marker.StartsWith("Products_", StringComparison.Ordinal) ||
            !Guid.TryParseExact(marker["Products_".Length..], "N", out _))
        {
            throw new InvalidOperationException("Expected a disposable loopback database; refusing migration.");
        }

        var connectionString = connection.ConnectionString;
        await db.Database.MigrateAsync(token);
        if (await db.Products.Where(p => p.Id == 100000)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, marker), token) != 1)
        {
            throw new InvalidOperationException("Missing seed product.");
        }

        await using var api = new ApiProcess();
        var client = await api.StartAsync(connectionString, marker, token);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var proxy = Path.Combine(directory.FullName, "proxy.json");
            var routes = new Dictionary<string, object> { ["/api/**"] = new { target = client.BaseAddress } };
            await File.WriteAllTextAsync(proxy, JsonSerializer.Serialize(routes), token);
            var start = new ProcessStartInfo("node")
            {
                ArgumentList = { "node_modules/@playwright/test/cli.js", "test" },
                Environment = { ["E2E_PROXY"] = proxy, ["E2E_MARKER"] = marker }
            };
            foreach (var argument in args)
            {
                start.ArgumentList.Add(argument);
            }
            using var child = Process.Start(start)!;
            try
            {
                await child.WaitForExitAsync(token);
                return child.ExitCode;
            }
            finally
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                }
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
