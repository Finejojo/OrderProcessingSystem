using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderProcessing.Application.Events;
using OrderProcessing.Domain.Entities;
using OrderProcessing.Domain.Enums;
using OrderProcessing.Infrastructure.BackgroundJobs;
using OrderProcessing.Infrastructure.Persistence;

namespace OrderProcessing.Tests.BackgroundJobs;

public class OrderEventProcessorTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static Mock<IServiceScopeFactory> BuildScopeFactory(IPublisher publisher, AppDbContext? db = null)
    {
        var sp = new Mock<IServiceProvider>();
        sp.Setup(s => s.GetService(typeof(IPublisher))).Returns(publisher);
        if (db is not null)
            sp.Setup(s => s.GetService(typeof(AppDbContext))).Returns(db);

        var scope = new Mock<IServiceScope>();
        scope.Setup(s => s.ServiceProvider).Returns(sp.Object);

        var factory = new Mock<IServiceScopeFactory>();
        factory.Setup(f => f.CreateScope()).Returns(scope.Object);
        return factory;
    }

    private static OrderEventProcessor CreateProcessor(
        OrderEventQueue queue,
        IPublisher publisher,
        AppDbContext? db = null) =>
        new(queue,
            BuildScopeFactory(publisher, db).Object,
            NullLogger<OrderEventProcessor>.Instance,
            _ => TimeSpan.Zero);

    [Fact]
    public async Task ProcessesEvent_CallsPublisher()
    {
        var publisherMock = new Mock<IPublisher>();
        var queue = new OrderEventQueue();
        var processor = CreateProcessor(queue, publisherMock.Object);

        var order = Order.Create("test@example.com");
        var evt = new OrderPlacedEvent(order);

        var published = new TaskCompletionSource();
        publisherMock
            .Setup(p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()))
            .Callback(() => published.TrySetResult())
            .Returns(Task.CompletedTask);

        queue.Enqueue(evt);

        using var cts = new CancellationTokenSource();
        _ = processor.StartAsync(cts.Token);

        await published.Task.WaitAsync(TimeSpan.FromSeconds(5));

        publisherMock.Verify(
            p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);

        await cts.CancelAsync();
    }

    [Fact]
    public async Task ProcessesEvent_RetriesOnTransientFailure_ThenSucceeds()
    {
        var callCount = 0;
        var publisherMock = new Mock<IPublisher>();
        publisherMock
            .Setup(p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                return callCount < 3
                    ? Task.FromException(new Exception("transient"))
                    : Task.CompletedTask;
            });

        var queue = new OrderEventQueue();
        var processor = CreateProcessor(queue, publisherMock.Object);
        var evt = new OrderPlacedEvent(Order.Create("test@example.com"));

        await processor.ProcessWithRetryAsync(evt, CancellationToken.None);

        publisherMock.Verify(
            p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(3), "should attempt twice on failure then succeed on the third try");
    }

    [Fact]
    public async Task ProcessesEvent_MarksOrderAsFailed_WhenAllRetriesExhausted()
    {
        await using var db = CreateDb();
        var order = Order.Create("test@example.com");
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var publisherMock = new Mock<IPublisher>();
        publisherMock
            .Setup(p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Payment gateway down"));

        var queue = new OrderEventQueue();
        var processor = CreateProcessor(queue, publisherMock.Object, db);
        var evt = new OrderPlacedEvent(order);

        await processor.ProcessWithRetryAsync(evt, CancellationToken.None);

        order.Status.Should().Be(OrderStatus.Failed,
            "the processor must persist Failed status after all retries are exhausted");

        publisherMock.Verify(
            p => p.Publish(It.IsAny<OrderPlacedEvent>(), It.IsAny<CancellationToken>()),
            Times.Exactly(3), "should have attempted MaxRetries times before giving up");
    }
}
