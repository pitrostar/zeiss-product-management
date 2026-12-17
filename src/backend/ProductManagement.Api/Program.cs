using System.Text.Json.Serialization;
using ProductManagement.Api;
using ProductManagement.Infrastructure;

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

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Products v1"));
}

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

// Required by integration tests using WebApplicationFactory.
public partial class Program
{
}
