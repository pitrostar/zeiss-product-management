using ProductManagement.Application.Products;

namespace ProductManagement.Api;

internal static class DependencyInjection
{
    public static IServiceCollection AddProductUseCases(this IServiceCollection services) =>
        services.AddSingleton(TimeProvider.System)
            .AddScoped<ProductCommands>()
            .AddScoped<ProductQueries>();
}
