using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderProcessing.Domain.Entities;

namespace OrderProcessing.Infrastructure.Persistence.Seed;

public static class DataSeeder
{
    public static async Task SeedAsync(IHost app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        await db.Database.MigrateAsync();

        if (await db.Products.AnyAsync()) return;

        logger.LogInformation("Seeding initial product data...");

        db.Products.AddRange(
            Product.Create("Wireless Headphones", "HDPH-001", 79.99m, 50),
            Product.Create("Mechanical Keyboard", "KBRD-001", 129.99m, 30),
            Product.Create("USB-C Hub", "HUBC-001", 39.99m, 100),
            Product.Create("4K Webcam", "WCAM-001", 89.99m, 25),
            Product.Create("Laptop Stand", "LSTD-001", 49.99m, 75)
        );

        await db.SaveChangesAsync();
        logger.LogInformation("Seed completed.");
    }
}
