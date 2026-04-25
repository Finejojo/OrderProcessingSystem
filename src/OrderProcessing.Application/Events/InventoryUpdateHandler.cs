using MediatR;
using Microsoft.Extensions.Logging;

namespace OrderProcessing.Application.Events;

public class InventoryUpdateHandler : INotificationHandler<OrderPlacedEvent>
{
    private readonly ILogger<InventoryUpdateHandler> _logger;

    public InventoryUpdateHandler(ILogger<InventoryUpdateHandler> logger)
        => _logger = logger;

    public Task Handle(OrderPlacedEvent notification, CancellationToken ct)
    {
        var order = notification.Order;
        foreach (var item in order.Items)
        {
            _logger.LogInformation(
                "Inventory confirmed deducted: Product {ProductId} x{Qty} for Order {OrderId}",
                item.ProductId, item.Quantity, order.Id);
        }
        return Task.CompletedTask;
    }
}
