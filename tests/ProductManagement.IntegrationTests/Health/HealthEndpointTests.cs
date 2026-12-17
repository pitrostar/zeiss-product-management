using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProductManagement.IntegrationTests.Health;

public sealed class HealthEndpointTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthEndpointTests(
        WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetHealth_WhenApplicationIsRunning_ReturnsOk()
    {
        // Arrange
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=127.0.0.1,1;Database=HealthTest"));
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            "/health",
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
