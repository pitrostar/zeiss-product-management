using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ProductManagement.Api;
using ProductManagement.Infrastructure;
using ProductManagement.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Register application services.
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict)
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ApiErrors.InvalidModel);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddOpenApi(ProductOpenApi.Configure);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddProductUseCases();
builder.Services.AddPersistence(builder.Configuration);

if (args is ["migrate"])
{
    await using var migrationHost = builder.Build();
    try
    {
        await using var scope = migrationHost.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await database.Database.MigrateAsync(migrationHost.Lifetime.ApplicationStopping);
    }
    catch (Exception exception)
    {
        migrationHost.Logger.LogError("Database migration failed ({ErrorType}).", exception.GetType().Name);
        Environment.ExitCode = 1;
    }

    return;
}

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Assessment"))
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Products v1"));
}

app.MapControllers();
app.MapHealthChecks("/health");

app.MapGet("/ready", async (ApplicationDbContext database, CancellationToken token) =>
    await database.Database.CanConnectAsync(token)
        ? Results.Ok()
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .ExcludeFromDescription();

await app.RunAsync();

// Required by integration tests using WebApplicationFactory.
public partial class Program
{
}
