using MediatR;
using Microsoft.Extensions.Logging;

namespace OrderProcessing.Application.Events;

public class NotificationHandler : INotificationHandler<OrderPlacedEvent>
{
    private readonly ILogger<NotificationHandler> _logger;

    public NotificationHandler(ILogger<NotificationHandler> logger)
        => _logger = logger;

    public async Task Handle(OrderPlacedEvent notification, CancellationToken ct)
    {
        var order = notification.Order;

        await Task.Delay(20, ct);

        _logger.LogInformation(
            "Order confirmation email sent to {Email} for Order {OrderId} (Total: {Amount:C})",
            order.CustomerEmail, order.Id, order.TotalAmount);
    }
}
