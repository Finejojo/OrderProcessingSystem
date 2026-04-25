using MediatR;
using OrderProcessing.Application.DTOs;

namespace OrderProcessing.Application.Orders.Commands.PlaceOrder;

public record PlaceOrderCommand(
    string CustomerEmail,
    List<OrderItemRequest> Items,
    string? IdempotencyKey = null
) : IRequest<OrderResponse>;
