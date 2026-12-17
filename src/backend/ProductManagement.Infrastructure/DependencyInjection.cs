using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProductManagement.Application.Products;
using ProductManagement.Infrastructure.Persistence;

namespace ProductManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = GetConnectionString(configuration);
        services.AddScoped<IProductRepository, ProductRepository>();
        return services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        // Explicit local mode must never redirect a local migration to an external server.
        var password = configuration["LocalSql:Password"];
        if (password is null)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Set ConnectionStrings:DefaultConnection or use the local database helper.");
            }

            return connectionString;
        }

        if (string.IsNullOrWhiteSpace(password) ||
            !int.TryParse(configuration["LocalSql:Port"], out var port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Local SQL Server requires a password and a valid host port.");
        }

        return new SqlConnectionStringBuilder
        {
            DataSource = $"127.0.0.1,{port}",
            InitialCatalog = "ProductManagementDb",
            UserID = "sa",
            Password = password,
            Encrypt = true,
            TrustServerCertificate = true
        }.ConnectionString;
    }
}
