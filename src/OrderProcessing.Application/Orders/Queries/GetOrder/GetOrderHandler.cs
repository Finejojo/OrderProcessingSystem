using MediatR;
using OrderProcessing.Application.DTOs;
using OrderProcessing.Application.Interfaces;

namespace OrderProcessing.Application.Orders.Queries.GetOrder;

public class GetOrderHandler : IRequestHandler<GetOrderQuery, OrderResponse?>
{
    private readonly IOrderRepository _orders;

    public GetOrderHandler(IOrderRepository orders) => _orders = orders;

    public async Task<OrderResponse?> Handle(GetOrderQuery query, CancellationToken ct)
    {
        var order = await _orders.GetByIdAsync(query.OrderId, ct);
        if (order is null) return null;

        return new OrderResponse(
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
}
