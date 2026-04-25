using MediatR;
using OrderProcessing.Application.DTOs;

namespace OrderProcessing.Application.Orders.Queries.GetOrder;

public record GetOrderQuery(Guid OrderId) : IRequest<OrderResponse?>;
