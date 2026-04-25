namespace OrderProcessing.Application.DTOs;

public record PlaceOrderRequest(
    string CustomerEmail,
    List<OrderItemRequest> Items,
    string? IdempotencyKey = null
);

public record OrderItemRequest(Guid ProductId, int Quantity);
