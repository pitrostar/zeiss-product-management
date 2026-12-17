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
    public async Task ProductionAsync_HidesUnexpectedFailureDetails()
    {
        await using var factory = Host("Production", new ArgumentException("SELECT private FROM internal; Server=private"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/products", Token);

        var problem = await ProductHttpTests.ProblemAsync(response, 500, "internal_error");
        Assert.DoesNotContain("private", problem.GetRawText());
        Assert.False(problem.TryGetProperty("exception", out _));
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
