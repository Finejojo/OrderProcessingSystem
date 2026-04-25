using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderProcessing.Application.Events;
using OrderProcessing.Application.Interfaces;
using OrderProcessing.Infrastructure.Persistence;

namespace OrderProcessing.Infrastructure.BackgroundJobs;

public sealed class OrderEventProcessor : BackgroundService
{
    private const int MaxRetries = 3;

    private readonly IOrderEventQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderEventProcessor> _logger;
    private readonly Func<int, TimeSpan> _retryDelay;

    public OrderEventProcessor(
        IOrderEventQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderEventProcessor> logger)
        : this(queue, scopeFactory, logger, attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt))) { }

    internal OrderEventProcessor(
        IOrderEventQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<OrderEventProcessor> logger,
        Func<int, TimeSpan> retryDelay)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _retryDelay = retryDelay;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        _logger.LogInformation("Order event processor started");
        await foreach (var evt in _queue.ReadAllAsync(ct))
            await ProcessWithRetryAsync(evt, ct);
    }

    internal async Task ProcessWithRetryAsync(OrderPlacedEvent evt, CancellationToken ct)
    {
        Exception? lastException = null;

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
                await publisher.Publish(evt, ct);
                return;
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (attempt < MaxRetries)
                {
                    var delay = _retryDelay(attempt);
                    _logger.LogWarning(ex,
                        "Event processing attempt {Attempt}/{Max} failed for Order {OrderId}. Retrying in {Delay}s",
                        attempt, MaxRetries, evt.Order.Id, delay.TotalSeconds);
                    await Task.Delay(delay, ct);
                }
            }
        }

        _logger.LogError(lastException,
            "Event processing permanently failed for Order {OrderId} after {Max} attempts. Marking as failed",
            evt.Order.Id, MaxRetries);

        await MarkOrderFailedAsync(evt.Order.Id, lastException!.Message, ct);
    }

    private async Task MarkOrderFailedAsync(Guid orderId, string reason, CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var order = await db.Orders.FindAsync([orderId], ct);
            if (order is not null)
            {
                order.Fail(reason);
                await db.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist Failed status for Order {OrderId}", orderId);
        }
    }
}
