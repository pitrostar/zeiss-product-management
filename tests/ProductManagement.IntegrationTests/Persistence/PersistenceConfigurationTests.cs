using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProductManagement.Infrastructure;
using ProductManagement.Infrastructure.Persistence;

namespace ProductManagement.IntegrationTests.Persistence;

public sealed class PersistenceConfigurationTests
{
    [Fact]
    public void AddPersistence_LocalSettings_KeepSpecialCharactersInPasswordAndTargetLoopback()
    {
        const string synthetic = " ;Password=\"x\";$one$$two='three' ";
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=sqlserver;Database=Other",
            ["LocalSql:Password"] = synthetic,
            ["LocalSql:Port"] = "15433"
        };

        using var provider = new ServiceCollection().AddPersistence(configuration).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var settings = new SqlConnectionStringBuilder(db.Database.GetConnectionString());

        Assert.Equal("127.0.0.1,15433", settings.DataSource);
        Assert.Equal("ProductManagementDb", settings.InitialCatalog);
        Assert.Equal(synthetic, settings.Password);
    }

    [Fact]
    public void AddPersistence_ExternalConnection_UsesConfiguredServer()
    {
        var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=sqlserver;Database=ProductManagementDb"
        };

        using var provider = new ServiceCollection().AddPersistence(configuration).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal("sqlserver", db.Database.GetDbConnection().DataSource);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "1433")]
    [InlineData("synthetic", "0")]
    [InlineData("synthetic", "65536")]
    public void AddPersistence_MissingOrInvalidSettings_FailsAtRegistration(string? password, string? port)
    {
        var configuration = new ConfigurationManager
        {
            ["LocalSql:Password"] = password,
            ["LocalSql:Port"] = port
        };

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddPersistence(configuration));
    }
}
