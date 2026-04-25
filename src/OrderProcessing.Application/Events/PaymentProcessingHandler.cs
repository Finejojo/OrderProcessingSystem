using MediatR;
using Microsoft.Extensions.Logging;

namespace OrderProcessing.Application.Events;

public class PaymentProcessingHandler : INotificationHandler<OrderPlacedEvent>
{
    private readonly ILogger<PaymentProcessingHandler> _logger;

    public PaymentProcessingHandler(ILogger<PaymentProcessingHandler> logger)
        => _logger = logger;

    public async Task Handle(OrderPlacedEvent notification, CancellationToken ct)
    {
        var order = notification.Order;
        _logger.LogInformation(
            "Processing payment for Order {OrderId} | Customer: {Email} | Amount: {Amount:C}",
            order.Id, order.CustomerEmail, order.TotalAmount);

        await Task.Delay(50, ct);

        _logger.LogInformation("Payment approved for Order {OrderId}", order.Id);
    }
}
