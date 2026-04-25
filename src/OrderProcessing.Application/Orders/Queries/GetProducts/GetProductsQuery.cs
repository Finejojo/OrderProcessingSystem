using MediatR;
using OrderProcessing.Application.DTOs;

namespace OrderProcessing.Application.Orders.Queries.GetProducts;

public record GetProductsQuery : IRequest<IReadOnlyList<ProductResponse>>;
