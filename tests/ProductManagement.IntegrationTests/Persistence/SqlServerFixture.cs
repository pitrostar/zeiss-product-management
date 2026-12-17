using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Infrastructure.Persistence;
using Testcontainers.MsSql;

namespace ProductManagement.IntegrationTests.Persistence;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string Image = "mcr.microsoft.com/mssql/server@sha256:8b39805405ae65bd6342cc9e848ee8fe33f7af819b85899654610c368ebfb901";

    private readonly MsSqlContainer _server = new MsSqlBuilder(Image)
        .WithPassword($"Test!{Guid.NewGuid():N}")
        .WithCreateParameterModifier(parameters =>
            (parameters.HostConfig?.PortBindings?["1433/tcp"].Single()
                ?? throw new InvalidOperationException("Missing SQL Server port binding.")).HostIP = "127.0.0.1")
        .Build();

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await _server.StartAsync(timeout.Token);
    }

    public DbContextOptions<ApplicationDbContext> NewDatabase()
    {
        var connection = new SqlConnectionStringBuilder(_server.GetConnectionString())
        {
            InitialCatalog = $"Products_{Guid.NewGuid():N}",
            Pooling = false
        };

        return new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection.ConnectionString)
            .Options;
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}

[CollectionDefinition]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
}
