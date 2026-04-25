using OrderProcessing.Api.Endpoints;
using OrderProcessing.Api.Middleware;
using OrderProcessing.Application;
using OrderProcessing.Infrastructure;
using OrderProcessing.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Order Processing API",
        Version = "v1",
        Description = "Resilient order processing system with optimistic concurrency and idempotent requests."
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapOrderEndpoints();
app.MapProductEndpoints();

await DataSeeder.SeedAsync(app);

app.Run();

// Exposed for integration testing
public partial class Program { }
