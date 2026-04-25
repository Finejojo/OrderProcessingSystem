using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Interfaces;
using OrderProcessing.Application.Orders.Commands.PlaceOrder;
using OrderProcessing.Domain.Entities;
using OrderProcessing.Domain.Exceptions;
using OrderProcessing.Infrastructure.Persistence;
using OrderProcessing.Infrastructure.Persistence.Repositories;

namespace OrderProcessing.Tests.Orders;

public class PlaceOrderConcurrencyTests : IAsyncLifetime
{
    private const string ConnectionString =
        @"Server=localhost\SQLSERVER;Database=OrderProcessingDb;Trusted_Connection=True;TrustServerCertificate=True;";

    private readonly List<Guid> _testProductIds = [];

    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString)
            .Options);

    private static PlaceOrderHandler CreateHandler(AppDbContext db) =>
        new(new OrderRepository(db),
            new ProductRepository(db),
            db,
            Mock.Of<IOrderEventQueue>(),
            NullLogger<PlaceOrderHandler>.Instance);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = CreateDb();

        foreach (var productId in _testProductIds)
        {
            var orderIds = await db.OrderItems
                .Where(oi => oi.ProductId == productId)
                .Select(oi => oi.OrderId)
                .Distinct()
                .ToListAsync();

            if (orderIds.Count > 0)
            {
                var orders = await db.Orders.Where(o => orderIds.Contains(o.Id)).ToListAsync();
                db.Orders.RemoveRange(orders);
            }

            var product = await db.Products.FindAsync(productId);
            if (product is not null)
                db.Products.Remove(product);
        }

        await db.SaveChangesAsync();
    }

    private async Task<Product> SeedProductAsync(int stock)
    {
        await using var db = CreateDb();
        var product = Product.Create("Concurrent Widget", $"CONC-{Guid.NewGuid():N}", 10.00m, stock);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        _testProductIds.Add(product.Id);
        return product;
    }

    private static async Task<OrderResponse?> TryPlaceOrderAsync(Guid productId, int quantity = 1)
    {
        await using var db = CreateDb();
        try
        {
            return await CreateHandler(db).Handle(
                new PlaceOrderCommand("test@example.com", [new(productId, quantity)]),
                CancellationToken.None);
        }
        catch (InsufficientStockException)      { return null; }
        catch (DbUpdateConcurrencyException)    { return null; }
    }

    private static async Task<int> GetStockAsync(Guid productId)
    {
        await using var db = CreateDb();
        return (await db.Products.FindAsync(productId))!.StockQuantity;
    }

    [Fact]
    public async Task ConcurrentOrders_OnlyOneSucceeds_WhenLastUnitContested()
    {
        var product = await SeedProductAsync(stock: 1);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 2)
                      .Select(_ => TryPlaceOrderAsync(product.Id)));

        results.Count(r => r is not null).Should().Be(1,
            "only one request can win the last unit — the second must be rejected");

        (await GetStockAsync(product.Id)).Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentOrders_AllSucceed_WhenStockIsAmple()
    {
        var product = await SeedProductAsync(stock: 10);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 3)
                      .Select(_ => TryPlaceOrderAsync(product.Id)));

        results.Should().AllSatisfy(r =>
        {
            r.Should().NotBeNull();
            r!.Status.Should().Be("Confirmed");
        }, "all requests should succeed when stock is sufficient and concurrency fits within the retry budget");

        (await GetStockAsync(product.Id)).Should().Be(7); // 10 - 3
    }

    [Fact]
    public async Task ConcurrentOrders_NeverOversells_UnderHighContention()
    {
        const int initialStock = 3;
        var product = await SeedProductAsync(stock: initialStock);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 10)
                      .Select(_ => TryPlaceOrderAsync(product.Id)));

        var successCount = results.Count(r => r is not null);
        var finalStock   = await GetStockAsync(product.Id);

        finalStock.Should().BeGreaterOrEqualTo(0,
            "stock must never go negative regardless of concurrency");

        (successCount + finalStock).Should().Be(initialStock,
            "every unit is either still in stock or was sold — the total must always equal the initial quantity");
    }
}
