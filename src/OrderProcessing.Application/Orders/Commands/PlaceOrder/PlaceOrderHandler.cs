using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Events;
using OrderProcessing.Application.Interfaces;
using OrderProcessing.Domain.Entities;
using OrderProcessing.Domain.Exceptions;

namespace OrderProcessing.Application.Orders.Commands.PlaceOrder;

public class PlaceOrderHandler : IRequestHandler<PlaceOrderCommand, OrderResponse>
{
    private const int MaxRetries = 3;

    private readonly IOrderRepository _orders;
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _uow;
    private readonly IOrderEventQueue _queue;
    private readonly ILogger<PlaceOrderHandler> _logger;

    public PlaceOrderHandler(
        IOrderRepository orders,
        IProductRepository products,
        IUnitOfWork uow,
        IOrderEventQueue queue,
        ILogger<PlaceOrderHandler> logger)
    {
        _orders = orders;
        _products = products;
        _uow = uow;
        _queue = queue;
        _logger = logger;
    }

    public async Task<OrderResponse> Handle(PlaceOrderCommand cmd, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(cmd.IdempotencyKey))
        {
            var existing = await _orders.GetByIdempotencyKeyAsync(cmd.IdempotencyKey, ct);
            if (existing is not null)
            {
                _logger.LogInformation("Duplicate request detected for idempotency key {Key}", cmd.IdempotencyKey);
                return ToResponse(existing);
            }
        }

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                return await PlaceOrderAttemptAsync(cmd, ct);
            }
            catch (DbUpdateConcurrencyException ex) when (attempt < MaxRetries)
            {
                _logger.LogWarning(
                    "Concurrency conflict on attempt {Attempt}/{Max} for order. Retrying...",
                    attempt, MaxRetries);

                foreach (var entry in ex.Entries)
                    await entry.ReloadAsync(ct);
            }
        }

        return await PlaceOrderAttemptAsync(cmd, ct);
    }

    private async Task<OrderResponse> PlaceOrderAttemptAsync(PlaceOrderCommand cmd, CancellationToken ct)
    {
        if (!cmd.Items.Any())
            throw new DomainException("Order must contain at least one item.");

        var order = Order.Create(cmd.CustomerEmail, cmd.IdempotencyKey);

        foreach (var line in cmd.Items)
        {
            if (line.Quantity <= 0)
                throw new DomainException($"Quantity must be greater than zero for product {line.ProductId}.");

            var product = await _products.GetByIdAsync(line.ProductId, ct)
                ?? throw new ProductNotFoundException(line.ProductId);

            product.DeductStock(line.Quantity);
            order.AddItem(product, line.Quantity);
        }

        order.Confirm();
        await _orders.AddAsync(order, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Order {OrderId} placed for {Email}", order.Id, order.CustomerEmail);

        _queue.Enqueue(new OrderPlacedEvent(order));

        return ToResponse(order);
    }

    private static OrderResponse ToResponse(Order order) => new(
        order.Id,
        order.CustomerEmail,
        order.Status.ToString(),
        order.TotalAmount,
        order.CreatedAt,
        order.Items.Select(i => new OrderItemResponse(
            i.ProductId, i.ProductName, i.Quantity, i.UnitPrice, i.LineTotal
        )).ToList()
    );
}
