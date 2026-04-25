using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Events;
using OrderProcessing.Application.Interfaces;
using OrderProcessing.Application.Orders.Commands.PlaceOrder;
using OrderProcessing.Domain.Entities;
using OrderProcessing.Domain.Exceptions;
using OrderProcessing.Infrastructure.Persistence;
using OrderProcessing.Infrastructure.Persistence.Repositories;

namespace OrderProcessing.Tests.Orders;

public class PlaceOrderHandlerTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static PlaceOrderHandler CreateHandler(AppDbContext db, IOrderEventQueue? queue = null)
    {
        queue ??= Mock.Of<IOrderEventQueue>();
        return new PlaceOrderHandler(
            new OrderRepository(db),
            new ProductRepository(db),
            db,
            queue,
            NullLogger<PlaceOrderHandler>.Instance);
    }

    [Fact]
    public async Task Handle_ValidOrder_ReturnsConfirmedOrder()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-001", 10.00m, 50);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 3)]);

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.Status.Should().Be("Confirmed");
        result.TotalAmount.Should().Be(30.00m);
        result.Items.Should().HaveCount(1);
        result.Items[0].Quantity.Should().Be(3);
    }

    [Fact]
    public async Task Handle_ProductNotFound_ThrowsProductNotFoundException()
    {
        await using var db = CreateDb();
        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(Guid.NewGuid(), 1)]);

        var act = () => handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ProductNotFoundException>();
    }

    [Fact]
    public async Task Handle_InsufficientStock_ThrowsInsufficientStockException()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-002", 10.00m, 2);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 5)]);

        var act = () => handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task Handle_DeductsStockCorrectly()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-003", 10.00m, 20);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 7)]);
        await handler.Handle(cmd, CancellationToken.None);

        var updated = await db.Products.FindAsync(product.Id);
        updated!.StockQuantity.Should().Be(13);
    }

    [Fact]
    public async Task Handle_DuplicateIdempotencyKey_ReturnsSameOrder()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-004", 10.00m, 50);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 1)], "idem-key-123");

        var first = await handler.Handle(cmd, CancellationToken.None);
        var second = await handler.Handle(cmd, CancellationToken.None);

        second.Id.Should().Be(first.Id);

        var updated = await db.Products.FindAsync(product.Id);
        updated!.StockQuantity.Should().Be(49);
    }

    [Fact]
    public async Task Handle_EnqueuesOrderPlacedEvent()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-005", 10.00m, 50);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var queueMock = new Mock<IOrderEventQueue>();
        var handler = CreateHandler(db, queueMock.Object);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 1)]);

        await handler.Handle(cmd, CancellationToken.None);

        queueMock.Verify(q => q.Enqueue(It.IsAny<OrderPlacedEvent>()), Times.Once);
    }

    [Fact]
    public async Task Handle_EmptyItems_ThrowsDomainException()
    {
        await using var db = CreateDb();
        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", []);

        var act = () => handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("*at least one item*");
    }

    [Fact]
    public async Task Handle_ZeroQuantity_ThrowsDomainException()
    {
        await using var db = CreateDb();
        var product = Product.Create("Widget", "WGT-006", 10.00m, 50);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(product.Id, 0)]);

        var act = () => handler.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task Handle_MultipleProducts_CalculatesTotalCorrectly()
    {
        await using var db = CreateDb();
        var p1 = Product.Create("Widget A", "WGT-A", 10.00m, 50);
        var p2 = Product.Create("Widget B", "WGT-B", 25.50m, 50);
        db.Products.AddRange(p1, p2);
        await db.SaveChangesAsync();

        var handler = CreateHandler(db);
        var cmd = new PlaceOrderCommand("test@example.com", [new(p1.Id, 2), new(p2.Id, 3)]);

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.TotalAmount.Should().Be(10m * 2 + 25.50m * 3);
        result.Items.Should().HaveCount(2);
    }
}
